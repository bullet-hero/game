using System;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.Shared;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Enter/exit Prefab Mode: editing a Prefab template's content, entered through a specific
    /// placed PrefabObject instance (see root CLAUDE.md's Prefab-system plan) but NOT tied to it
    /// once active - Prefab Mode is a self-contained data editor over the template's own Objects,
    /// deliberately isolated from the rest of the editor (no shared selection, see SelectionService.
    /// Select; no live preview, see PrefabTimelineView's own header comment). Does NOT build a
    /// synthetic Level or an isolated undo stack - it just repoints GameData.ActiveObjectScope/
    /// ActivePrefabId at the referenced Prefab (already wired everywhere edits/reads need it - see
    /// LevelEditorOperation.TargetScope, EditorExtensions, LevelEditor.ResyncIfPrefabScoped), so
    /// every existing operation/view keeps working unmodified. ActivePlacement/ActivePrefab below are
    /// this service's OWN local state (breadcrumb/"is this the one being edited" UI only, e.g.
    /// EditorView/InspectorPrefabView) - GameData itself no longer tracks which placement Prefab Mode
    /// was entered through. Selection is cleared on both Enter and Exit rather than saved/restored -
    /// an id selected in one scope is meaningless in the other (see SelectionService), and clearing
    /// is simpler than snapshotting for no real UX loss.
    /// </summary>
    public class PrefabModeService
    {
        private readonly GameData _gameData;
        private readonly SelectionService _selection;
        private readonly KeySelectionService _keySelection;
        private readonly EditorPanelsService _panels;

        private readonly Subject<bool> _modeChanged = new();

        /// <summary> Fires with true right after Enter, false right after Exit. </summary>
        public IObservable<bool> ModeChanged => _modeChanged;

        // A request-to-clear-highlight bridge, NOT owned/tracked state - PrefabTimelineView is the
        // sole owner of Prefab Mode's local highlight (see its own header comment), but a few UI
        // actions that need to clear it (e.g. InspectorRectView's "Select Parent" jumping to the
        // "Prefab" tab for a template-root object) can't reference PrefabTimelineView directly
        // without creating a circular DI dependency (PrefabTimelineView already depends on
        // InspectorView). Routed through this shared, lower-level service instead, which neither
        // side has a cycle with.
        private readonly Subject<Unit> _highlightClearRequested = new();
        public IObservable<Unit> HighlightClearRequested => _highlightClearRequested;
        public void RequestClearHighlight() => _highlightClearRequested.OnNext(Unit.Default);

        public bool IsActive { get; private set; }

        /// <summary> The placement Prefab Mode was entered through - null while inactive. Breadcrumb/
        /// UI-label state only (EditorView, InspectorPrefabView) - never used to target edits any
        /// more, see this type's own header comment. </summary>
        public PrefabObject ActivePlacement { get; private set; }

        public Prefab ActivePrefab { get; private set; }

        public PrefabModeService(GameData gameData, SelectionService selection,
            KeySelectionService keySelection, EditorPanelsService panels)
        {
            _gameData = gameData;
            _selection = selection;
            _keySelection = keySelection;
            _panels = panels;
        }

        // Nested Prefab Mode (editing a nested placement's own template while already inside another
        // Prefab Mode session) isn't supported in v1 - there's no context stack, so Exit always
        // returns straight to the level, not to whichever outer prefab was being edited. Refusing
        // to re-enter while already active is safer than silently losing that outer context.
        //
        // A PrefabId is the whole entry condition, and a placement is NOT part of it: a template
        // referenced by zero placements is ordinary, editable content (Prefab Mode derives its frame
        // range from Prefab.FrameDuration and never reads a placement's own Span - see
        // PrefabTimelineView's header), and a template placed only INSIDE another template would
        // otherwise be unreachable altogether, since its only placement lives in a scope that can be
        // opened only by entering Prefab Mode first. That is what LevelPrefabsView's own "Edit" row
        // button enters through.

        /// <summary> Whether Prefab Mode can open <paramref name="prefabId"/> - the one entry
        /// condition; every overload below funnels into it. </summary>
        public bool CanEnter(PrefabId prefabId)
        {
            return !IsActive && prefabId.IsEnabled()
                             && _gameData.ValidLevel && _gameData.Level.Resources.Prefabs.ContainsKey(prefabId);
        }

        public bool CanEnter(PrefabObject placement)
            => placement != null && CanEnter(placement.PrefabId);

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

            _selection.DeselectAll();
            _keySelection.DeselectAll();

            ActivePlacement = placement;
            ActivePrefab = prefab;
            _gameData.SetActiveScope(prefab);
            IsActive = true;

            _panels.SetBottomPanelTab(BottomPanelTab.Prefab);
            _panels.SetRightPanelTab(RightPanelTab.Prefab);
            _modeChanged.OnNext(true);
        }

        public void ExitPrefabMode()
        {
            if (!IsActive) return;

            _selection.DeselectAll();
            _keySelection.DeselectAll();

            ActivePlacement = null;
            ActivePrefab = null;
            _gameData.ResetActiveScope();
            IsActive = false;

            _panels.SetBottomPanelTab(BottomPanelTab.Level);
            _modeChanged.OnNext(false);
        }
    }
}