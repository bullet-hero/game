using System;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.Services.Shared;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Enter/exit Prefab Mode: editing a Prefab template's content through a specific placed
    /// PrefabObject instance (see root CLAUDE.md's Prefab-system plan). Does NOT build a synthetic
    /// Level or an isolated undo stack - it just repoints GameData.ActiveObjectScope/ActivePrefabId
    /// at the referenced Prefab (already wired everywhere edits/reads need it - see
    /// LevelEditorOperation.TargetScope, EditorExtensions, InspectorView, LevelEditor.ResyncIfPrefabScoped), so
    /// every existing operation/view keeps working unmodified. Selection is cleared on both Enter
    /// and Exit rather than saved/restored - an id selected in one scope is meaningless in the
    /// other (see SelectionService), and clearing is simpler than snapshotting for no real UX loss.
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

        public bool IsActive { get; private set; }
        /// <summary> The placement Prefab Mode was entered through - null while inactive. Its own
        /// StartFrame/EndFrame bound the Prefab Timeline (see that class), and it lives in whichever
        /// scope was active before Enter (level or an outer prefab), NOT in the template being
        /// edited - PrefabTimelineView reads/writes it via that outer scope, not ActiveObjectScope. </summary>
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
        public bool CanEnter(PrefabObject placement)
        {
            return !IsActive && placement != null && placement.PrefabId.IsEnabled()
                && _gameData.ValidLevel && _gameData.Level.Resources.Prefabs.ContainsKey(placement.PrefabId);
        }

        public void EnterPrefabMode(PrefabObject placement)
        {
            if (!CanEnter(placement)) return;

            var prefab = _gameData.Level.Resources.Prefabs[placement.PrefabId];

            // The placement's own host - whatever scope/counter is active RIGHT NOW, since that's
            // where the placement was selected from (see GameData.ActivePlacementHostScope's own
            // comment). Mirrors EditorExtensions.Execute's own TargetCounter resolution.
            var hostScope = _gameData.ActiveObjectScope;
            var hostCounter = _gameData.ActivePrefabId == null
                ? (IObjectIdCounter)_gameData.Level.Settings
                : (IObjectIdCounter)_gameData.ActiveObjectScope;

            _selection.DeselectAll();
            _keySelection.DeselectAll();

            ActivePlacement = placement;
            ActivePrefab = prefab;
            _gameData.SetActiveScope(prefab, placement, hostScope, hostCounter);
            IsActive = true;

            _panels.SetBottomPanelTab(BottomPanelTab.Prefab);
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

            _panels.SetBottomPanelTab(BottomPanelTab.Global);
            _modeChanged.OnNext(false);
        }
    }
}
