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
    /// Enter/exit Prefab Mode: editing a Prefab template's content, entered through a specific
    /// placed PrefabObject instance (see root CLAUDE.md's Prefab-system plan) but NOT tied to it
    /// once active - Prefab Mode is a self-contained data editor over the template's own Objects,
    /// with no live preview (see PrefabTimelineView's own header comment). Does NOT build a
    /// synthetic Level or an isolated undo stack - it just repoints GameData.ActiveObjectScope/
    /// ActivePrefabId at the referenced Prefab (already wired everywhere edits/reads need it - see
    /// LevelEditorOperation.TargetScope, EditorExtensions, LevelEditor.ResyncIfPrefabScoped), so
    /// every existing operation/view keeps working unmodified.
    /// SESSIONS NEST: a PrefabModeStack of frames is the state, ActivePrefab/ActivePlacement are the
    /// innermost one (breadcrumb/"is this the one being edited" UI only, e.g. EditorView/
    /// InspectorPrefabView) - GameData itself only ever knows the scope that is active now. Entering
    /// pushes, ExitPrefabMode pops ONE (back to the template that opened it) and ExitAllPrefabModes
    /// pops the lot. SelectionService is scope-relative and this is what keeps the scopes from
    /// mixing: the live selection is CLEARED on every transition, because an id selected in one
    /// scope is meaningless in another. What is restored on a pop is the frame's OWN remembered
    /// selection (ReportSelection, PrefabModeFrame.Selection) - per-template, so the author does not
    /// have to find their objects again in a scope they just came from.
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

        // A BRIDGE, NOT OWNED STATE - the live selection belongs to SelectionService, but the
        // surfaces that need to move it inside a template (InspectorRectView's "Select Parent",
        // InspectorPrefabModeView's rows, a pop restoring where the author was) reach it through
        // PrefabTimelineView, which they cannot reference without closing a circular DI dependency
        // (PrefabTimelineView already depends on InspectorView). Routed through this shared,
        // lower-level service instead, which neither side has a cycle with.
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

        // THE RETURN LEG of that same bridge, and it exists so a pop can put the author back where
        // they were. PrefabTimelineView cannot be referenced from here for the cycle reason above,
        // so it REPORTS the selection it just set and this records it on the frame that owns it -
        // one per open template, restored by PopTo.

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

        // WHAT MAKES A REPORT A LIE, and the reason ReportSelection has a guard at all: entering and
        // leaving both clear the selection as part of the transition, and that clear arrives here as
        // an ordinary report - erasing the very frame the pop is about to restore from. Reports made
        // while a transition is in flight are dropped.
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

        // A SESSION MAY NOT OUTLIVE THE LEVEL IT WAS OPENED IN. Nothing used to tell this service a
        // level had gone: the stack and GameData.ActivePrefabId survived a switch, so opening
        // another level from inside the editor left the toolbar status and the breadcrumb naming a
        // template from the previous one, and the Prefab tab rebuilding against it - an object graph
        // still alive in memory and attached to nothing.
        //
        // PlayerService.LevelDisposed rather than EditorService.LevelOpened, for two reasons. It
        // fires while the old level is going away instead of after the new one has arrived, so no
        // surface ever rebuilds against a dead template in between; and the dependency runs toward
        // a Root service, where EditorService would close a cycle - it reaches this service's own
        // EditorPanelsService through EditorSettingsView and EditorLevelsView.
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

        // ENTERING AND LEAVING MOVE THE FOLD ANSWER, so both ends say so. ExpansionService hands
        // out a different instance per scope, resolved on READ off GameData.ActivePrefabId - so
        // the moment the scope pointer moves, every folding surface is drawing by a state other
        // than the one it was built with, and nothing tells it. What that looked like is a
        // placement's children left listed on the level timeline after leaving Prefab Mode: the
        // level surfaces subscribe to LevelEditor.AnyApplied and to Expansions.Changed, and a
        // mode change is neither, so nothing rebuilt until an unrelated edit happened to.
        //
        // Notify rather than a channel of its own: "what is folded now answers differently" is
        // exactly what that signal means, and both surfaces already listen to it.
        private void NotifyFoldScopeChanged() => _expansions.Notify();

        // NESTED PREFAB MODE IS WHAT THE STACK BOUGHT. Sessions open on top of each other and
        // ExitPrefabMode pops one, returning to the template that opened it rather than to the
        // level - which is exactly what could not be done before, and the whole reason re-entering
        // used to be refused outright. What CanEnter still refuses is a template already open
        // FURTHER OUT (a navigation loop with no bottom) and a descent past
        // PrefabRules.MaxInheritanceLevel (the format's own bound, not a second one) - both live in
        // PrefabModeStack.CanPush, with the reasoning.
        //
        // A PrefabId is the whole entry condition, and a placement is NOT part of it: a template
        // referenced by zero placements is ordinary, editable content (Prefab Mode derives its frame
        // range from Prefab.FrameDuration and never reads a placement's own Span - see
        // PrefabTimelineView's header). A template placed only INSIDE another template is reached by
        // descending into the outer one, and LevelPrefabsView's own "Edit" row button is the
        // convenience that opens either kind without a placement to enter through.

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

        // THE PAIR OF PrefabPackService.CanPack, and the two are exhaustive on purpose: an object
        // that may be packed belongs to no template, and an object that may be OPENED belongs to
        // one. Every surface offering "Create Prefab From This" offers this in its place for the
        // objects the other one refuses - a placement itself, or one of its materialized children,
        // which has no template of its own and no inspector tab leading anywhere.
        //
        // Resolved against the ACTIVE scope, so it answers inside Prefab Mode as well: a nested
        // placement in the template being edited is a legitimate target, and opening it is an
        // ordinary push onto the session stack.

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

        // OPENING IS ONLY HALF OF IT: the author pointed at one object, and a session that opened on
        // whatever was selected last would make them find it again in a scope they have never seen.
        // So the inner object the pointed-at one stands for is selected straight after - the
        // placement's own root when the placement itself was pointed at. ONE object, whatever the
        // selection could hold: the author pointed at one thing.
        //
        // It goes through RequestSelection rather than through PrefabTimelineView, which cannot be
        // referenced from here (see that bridge's own comment). Order matters and holds: Enter fires
        // ModeChanged synchronously, so the timeline has already rebuilt by the time this line runs.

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

        // ONE EMISSION PER CALL whatever the number of frames popped, and it carries IsActive rather
        // than a literal false: a pop to another template is still an active session, and true is
        // what makes PrefabTimelineView rebuild at the new top instead of clearing itself.
        //
        // The selection is restored LAST, and the ordering is the one OpenAndHighlight already
        // relies on: ModeChanged is synchronous, so the timeline has rebuilt at the new top by the
        // time the request reaches it.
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

            // Spelled out rather than as an extended property pattern: this project compiles at
            // C# 9, where `{ Selection.Count: > 0 }` is a language version error.
            //
            // A COPY, never the frame's own set: restoring the selection reports it back through
            // ReportSelection (the transition is over by now), which clears and refills that very
            // set while the receiver is still enumerating it.
            if (_stack.Top is { } top && top.Selection.Count > 0)
                RequestSelection(new List<ObjectId>(top.Selection));
        }
    }
}