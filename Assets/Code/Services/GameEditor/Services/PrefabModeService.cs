using System;
using System.Collections.Generic;
using BH.Core.Services;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Enter/exit Prefab Mode: repoints GameData.ActiveObjectScope/ActivePrefabId at a template. Sessions
    /// NEST and the selection is cleared on every transition (Docs/Editor/PREFAB_MODE.md).
    /// </summary>
    public class PrefabModeService : IInitializable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly SelectionService _selection;
        private readonly KeySelectionService _keySelection;
        private readonly EditorPanelsService _panels;
        private readonly ExpansionService _expansions;
        private readonly PlayerService _playerService;

        private readonly Subject<bool> _modeChanged = new();
        private readonly CompositeDisposable _disposables = new(1);

        /// <summary> Fires with true right after Enter, false right after Exit. </summary>
        public IObservable<bool> ModeChanged => _modeChanged;

        // A bridge, not owned state: PrefabTimelineView cannot be referenced from the surfaces that move the
        // selection (circular DI via InspectorView), so they reach it through this lower-level service.
        private readonly Subject<Unit> _selectionClearRequested = new();
        public IObservable<Unit> SelectionClearRequested => _selectionClearRequested;
        public void RequestClearSelection() => _selectionClearRequested.OnNext(Unit.Default);

        // Its twin. It takes a COLLECTION because a pop restores everything the frame remembered,
        // and the single-object callers simply pass one.
        private readonly Subject<IReadOnlyCollection<ObjectId>> _selectionRequested = new();
        public IObservable<IReadOnlyCollection<ObjectId>> SelectionRequested => _selectionRequested;

        public void RequestSelection(IReadOnlyCollection<ObjectId> objectIds)
            => _selectionRequested.OnNext(objectIds);

        public void RequestSelection(ObjectId objectId) => RequestSelection(new[] { objectId });

        // The return leg: PrefabTimelineView REPORTS the selection it just set; it is recorded on the frame
        // that owns it.

        /// <summary> Records what is selected in the innermost open template. Dropped while a
        /// transition is in flight - see _transitioning. </summary>
        public void ReportSelection(IReadOnlyCollection<ObjectId> objectIds)
        {
            if (_transitioning) return;
            if (_stack.Top is not { } frame) return;

            frame.Selection.Clear();
            if (objectIds == null) return;
            foreach (var objectId in objectIds)
                frame.Selection.Add(objectId);
        }

        private readonly PrefabModeStack _stack = new();

        // Reports made while a transition is in flight are dropped: entering and leaving clear the selection,
        // and that report would erase the very frame a pop is about to restore from.
        private bool _transitioning;

        public bool IsActive => _stack.IsActive;

        /// <summary> How many templates are open - zero outside Prefab Mode. </summary>
        public int Depth => _stack.Depth;

        /// <summary> Every open session, OUTERMOST FIRST - what the breadcrumb and the toolbar status
        /// render as a chain (PrefabModeNames.Chain). </summary>
        public IReadOnlyList<PrefabModeFrame> Frames => _stack.Frames;

        /// <summary> The placement the INNERMOST session was entered through - null while inactive,
        /// and null for a session opened straight off the resource list. Breadcrumb/UI-label state
        /// only (EditorView, InspectorPrefabView) - never used to target edits any more, see this
        /// type's own header comment. </summary>
        public PrefabObject ActivePlacement => _stack.Top?.Placement;

        /// <summary> The template being edited right now - the innermost open session's. </summary>
        public Prefab ActivePrefab => _stack.Top?.Prefab;

        public PrefabModeService(GameData gameData, SelectionService selection,
            KeySelectionService keySelection, EditorPanelsService panels, ExpansionService expansions,
            PlayerService playerService)
        {
            _gameData = gameData;
            _selection = selection;
            _keySelection = keySelection;
            _panels = panels;
            _expansions = expansions;
            _playerService = playerService;
        }

        // A session may not outlive its level. PlayerService.LevelDisposed, not EditorService.LevelOpened: it
        // fires while the old level goes away, and the dependency runs toward Root (EditorService would close
        // a cycle via EditorPanelsService).
        public void Initialize()
        {
            _playerService.LevelDisposed.Subscribe(_ => ExitAllPrefabModes()).AddTo(_disposables);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _modeChanged.Dispose();
            _selectionClearRequested.Dispose();
            _selectionRequested.Dispose();
        }

        // Both ends notify: ExpansionService resolves per scope on READ, so a mode change is a silent swap
        // for the folding surfaces (a placement's children stayed listed after leaving Prefab Mode). Notify,
        // not a channel of its own.
        private void NotifyFoldScopeChanged() => _expansions.Notify();

        // CanEnter refuses a template already open further out (a loop) and a descent past
        // PrefabRules.MaxInheritanceLevel (PrefabModeStack.CanPush). A PrefabId is the whole entry condition;
        // a placement is not needed.

        /// <summary> Whether Prefab Mode can open <paramref name="prefabId"/> - the one entry
        /// condition; every overload below funnels into it. </summary>
        public bool CanEnter(PrefabId prefabId)
        {
            return prefabId.IsEnabled() && _gameData.ValidLevel
                                        && _gameData.Level.Resources.Prefabs.ContainsKey(prefabId)
                                        && _stack.CanPush(prefabId);
        }

        public bool CanEnter(PrefabObject placement)
            => placement != null && CanEnter(placement.PrefabId);

        // The pair of PrefabPackService.CanPack, exhaustive on purpose: what may be packed belongs to no
        // template, what may be OPENED belongs to one. Resolved against the ACTIVE scope, so nested
        // placements inside a template count.

        /// <summary> The placement <paramref name="objectId"/> belongs to - itself when it is one,
        /// its owner when it is a materialized copy, none otherwise - together with the
        /// template-inner object it stands for. </summary>
        public bool TryResolveOpenTarget(ObjectId objectId, out PrefabObject placement,
            out ObjectId innerId)
        {
            placement = null;
            innerId = ObjectId.Null;

            var scope = _gameData.ValidLevel ? _gameData.ActiveObjectScope : null;
            if (scope == null) return false;
            if (!scope.Objects.TryGetValue(objectId, out var obj)) return false;

            // A PLACEMENT STANDS FOR THE ROOT, which is the one inner object with no entry in
            // ObjectIds - it has no materialized copy beside the placement, being the placement
            // (see Prefab.Root).
            if (obj is PrefabObject self)
            {
                placement = self;
                innerId = ObjectId.PrefabRoot;
                return true;
            }

            return PrefabMaterializer.TryFindOwningPlacement(scope, objectId, out placement)
                   && PrefabRootUtils.TryGetInnerId(placement, objectId, out innerId);
        }

        /// <summary> The one object the current selection leads into - nothing for an empty or mixed
        /// selection, since opening a template is a single-target action. </summary>
        public bool TryResolveSelectedOpenTarget(out ObjectId objectId, out PrefabObject placement)
        {
            objectId = ObjectId.Null;
            placement = null;
            if (_selection.SelectedCount != 1) return false;

            foreach (var id in _selection.SelectedIds)
            {
                objectId = id;
                return TryResolveOpenTarget(id, out placement, out _);
            }

            return false;
        }

        // Opening is half of it: the inner object the pointed-at one stands for (a placement's root) is
        // selected straight after, through RequestSelection. Enter fires ModeChanged synchronously, so the
        // timeline has already rebuilt.

        /// <summary> Opens the template <paramref name="objectId"/> belongs to and selects what
        /// it stands for inside it. </summary>
        public void OpenAndHighlight(ObjectId objectId)
        {
            if (!TryResolveOpenTarget(objectId, out var placement, out var innerId)) return;
            if (!CanEnter(placement)) return;

            EnterPrefabMode(placement);
            RequestSelection(innerId);
        }

        /// <summary> Opens a template directly, with no placement to attribute it to (the resource
        /// list's own "Edit"). ActivePlacement stays null, which every consumer of it already
        /// tolerates. </summary>
        public void EnterPrefabMode(PrefabId prefabId) => Enter(prefabId, null);

        /// <summary> Opens the template <paramref name="placement"/> references, remembering the
        /// placement for labelling alone - see ActivePlacement. </summary>
        public void EnterPrefabMode(PrefabObject placement)
        {
            if (placement == null) return;
            Enter(placement.PrefabId, placement);
        }

        // The template is always resolved out of the level's own dictionary rather than taken from
        // the caller, so a stale copy held by a list row that has not refreshed since a removal
        // cannot become the active scope.
        private void Enter(PrefabId prefabId, PrefabObject placement)
        {
            if (!CanEnter(prefabId)) return;

            var prefab = _gameData.Level.Resources.Prefabs[prefabId];

            _transitioning = true;

            _selection.DeselectAll();
            _keySelection.DeselectAll();

            _stack.Push(new PrefabModeFrame(prefabId, prefab, placement));
            _gameData.SetActiveScope(prefab);

            _panels.SetBottomPanelTab(BottomPanelTab.Prefab);
            _panels.SetRightPanelTab(RightPanelTab.Prefab);
            NotifyFoldScopeChanged();
            _modeChanged.OnNext(true);

            _transitioning = false;
        }

        /// <summary> Closes the innermost session, returning to the template that opened it - or to
        /// the level when it was the only one open. </summary>
        public void ExitPrefabMode() => PopTo(_stack.Depth - 1);

        /// <summary> Closes every open session at once, returning straight to the level. </summary>
        public void ExitAllPrefabModes() => PopTo(0);

        // ONE emission per call whatever the number of frames popped, carrying IsActive (a pop to another
        // template stays active). The selection is restored LAST: ModeChanged is synchronous, so the timeline
        // rebuilt at the new top.
        private void PopTo(int depth)
        {
            if (depth < 0) depth = 0;
            if (depth >= _stack.Depth) return;

            _transitioning = true;

            _selection.DeselectAll();
            _keySelection.DeselectAll();

            while (_stack.Depth > depth)
                _stack.Pop();

            if (_stack.Top is { } outer) _gameData.SetActiveScope(outer.Prefab);
            else _gameData.ResetActiveScope();

            // Only on the way out to the level: a pop to another template stays on the Prefab tab,
            // which is where that template is drawn.
            if (!IsActive) _panels.SetBottomPanelTab(BottomPanelTab.Level);

            NotifyFoldScopeChanged();
            _modeChanged.OnNext(IsActive);

            _transitioning = false;

            // Spelled out: this project compiles at C# 9, where `{ Selection.Count: > 0 }` is an error. A
            // COPY, never the frame's own set: restoring reports back through ReportSelection, which refills
            // that set mid-enumeration.
            if (_stack.Top is { } top && top.Selection.Count > 0)
                RequestSelection(new List<ObjectId>(top.Selection));
        }
    }
}