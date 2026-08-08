using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Models;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using JetBrains.Annotations;
using UniRx;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    public enum LeftPanelTab { Hierarchy = 0, Console = 1 }
    public enum RightPanelTab { Object = 0, Keyframe = 1, Effect = 2, Audio = 3, Prefab = 4 }
    public enum BottomPanelTab { Level = 0, Local = 1, Audio = 2, Events = 3, Prefab = 4 }

    /// <summary>
    /// Single source of truth for "what part of the editor UI is currently active/visible" -
    /// left/right/bottom panel open state + which tab each TabView has selected, plus whether the
    /// two full-screen settings screens (LevelSettingsView/EditorSettingsView - they cover the
    /// whole EditorView while shown) are up. Previously the panel open/close plumbing lived
    /// scattered inside EditorView and nothing at all tracked tab selection or the settings
    /// screens - pulled out here so other systems (loop-range computation, tab-focus below, and
    /// whatever the events/audio timelines need later) have one place to read from instead of
    /// reaching into EditorView's private fields.
    ///
    /// Sub-views nested inside LevelSettingsView/EditorSettingsView (LevelMetadataView,
    /// EditorLevelsView, ...) don't get separate tracking here - SimpleUITK's View.IsVisible is
    /// already public on every one of them, so any caller already holding that reference can check
    /// activity directly without this service's help.
    ///
    /// State is polled once a frame (ITickable) rather than event-driven for panel-open/tab-index/
    /// screen-visibility - TabView/View expose no change events this codebase already trusts, and
    /// a single frame of latency on a UI navigation flag is imperceptible; ReactiveProperty only
    /// actually emits when a polled value changes, so this stays cheap.
    /// </summary>
    public class EditorPanelsService : IInitializable, IDisposable, ITickable
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly EditorSettings _editorSettings;
        private readonly SelectionService _objectSelection;
        private readonly KeySelectionService _keySelection;
        private readonly AudioSelectionService _audioSelection;
        private readonly LevelSettingsView _levelSettingsView;
        private readonly EditorSettingsView _editorSettingsView;

        private readonly VisualElement _containerPanel;
        private readonly VisualElement _previewPanel;

        private Panel _leftPanel;
        private Panel _rightPanel;
        private Panel _bottomPanel;

        private readonly TabView _leftTabView;
        private readonly TabView _rightTabView;
        private readonly TabView _bottomTabView;

        private readonly CompositeDisposable _disposables = new(8);

        // SelectionService.OnAdd fires both for a genuine new selection AND for
        // SelectionService.ReaffirmSelection() re-emitting OnAdd for whatever is ALREADY
        // selected after every LevelEditor operation (including a plain keyframe value edit,
        // which touches no selection at all) - the two are indistinguishable from the event
        // alone, so this tracks what was already known selected to tell them apart and only
        // switch tabs on the genuine case.
        private readonly HashSet<ObjectId> _knownSelectedObjects = new();

        public ReactiveProperty<bool> LeftPanelOpen { get; } = new();
        public ReactiveProperty<bool> RightPanelOpen { get; } = new();
        public ReactiveProperty<bool> BottomPanelOpen { get; } = new();

        // "Minimize all" (input-panel button next to mute) - Windows "show desktop" semantics:
        // first press snapshots which of the 3 panels are open right now and closes all of them;
        // second press restores exactly that snapshot, or opens all 3 if the snapshot was "none
        // open" (restoring nothing would be a no-op, which isn't a useful "un-minimize" action).
        public ReactiveProperty<bool> PanelsMinimized { get; } = new();
        private bool _savedLeftOpen;
        private bool _savedRightOpen;
        private bool _savedBottomOpen;

        public ReactiveProperty<LeftPanelTab> LeftTab { get; } = new(LeftPanelTab.Hierarchy);
        public ReactiveProperty<RightPanelTab> RightTab { get; } = new(RightPanelTab.Object);
        public ReactiveProperty<BottomPanelTab> BottomTab { get; } = new(BottomPanelTab.Local);

        public ReactiveProperty<bool> LevelSettingsActive { get; } = new();
        public ReactiveProperty<bool> EditorSettingsActive { get; } = new();

        /// <summary> False while a full-screen settings screen covers EditorView. </summary>
        public bool IsEditorViewActive => !LevelSettingsActive.Value && !EditorSettingsActive.Value;

        public bool IsLocalTimelineActive => BottomPanelOpen.Value && BottomTab.Value == BottomPanelTab.Local;
        public bool IsLevelTimelineActive => BottomPanelOpen.Value && BottomTab.Value == BottomPanelTab.Level;
        public bool IsPrefabTimelineActive => BottomPanelOpen.Value && BottomTab.Value == BottomPanelTab.Prefab;

        public EditorPanelsService(GameData gameData, PlayData playData, EditorSettings editorSettings,
            SelectionService objectSelection, KeySelectionService keySelection, AudioSelectionService audioSelection,
            LevelSettingsView levelSettingsView, EditorSettingsView editorSettingsView, VisualElement root)
        {
            _gameData = gameData;
            _playData = playData;
            _editorSettings = editorSettings;
            _objectSelection = objectSelection;
            _keySelection = keySelection;
            _audioSelection = audioSelection;
            _levelSettingsView = levelSettingsView;
            _editorSettingsView = editorSettingsView;

            _containerPanel = root.Q<VisualElement>("container-panel");
            _previewPanel = root.Q<VisualElement>("preview-panel");
            _leftPanel = new Panel(root, "left-panel", "left-panel-open", "left-panel-open", "left-panel-close");
            _rightPanel = new Panel(root, "right-panel", "right-panel-open", "right-panel-open", "right-panel-close");
            _bottomPanel = new Panel(root, "bottom-panel", "bottom-panel-open", "bottom-panel-open", "bottom-panel-close");

            _leftTabView = root.Q<TabView>("left-panel-tabview");
            _rightTabView = root.Q<TabView>("right-panel-tabview");
            _bottomTabView = root.Q<TabView>("bottom-panel-tabview");
        }

        public void Initialize()
        {
            _leftPanel.OpenButton.SubscribeCallback<ClickEvent>(OpenLeft).AddTo(_disposables);
            _leftPanel.CloseButton.SubscribeCallback<ClickEvent>(CloseLeft).AddTo(_disposables);
            _rightPanel.OpenButton.SubscribeCallback<ClickEvent>(OpenRight).AddTo(_disposables);
            _rightPanel.CloseButton.SubscribeCallback<ClickEvent>(CloseRight).AddTo(_disposables);
            _bottomPanel.OpenButton.SubscribeCallback<ClickEvent>(OpenBottom).AddTo(_disposables);
            _bottomPanel.CloseButton.SubscribeCallback<ClickEvent>(CloseBottom).AddTo(_disposables);

            _leftPanel.SetClose();
            _rightPanel.SetClose();
            _bottomPanel.SetClose();
            UpdatePanelSizes();
            
            _objectSelection.OnAdd.Subscribe(OnObjectSelectionAdd).AddTo(_disposables);
            _objectSelection.OnRemove.Subscribe(id => _knownSelectedObjects.Remove(id)).AddTo(_disposables);
            _keySelection.OnAdd.Subscribe(_ => SetRightPanelTab(RightPanelTab.Keyframe)).AddTo(_disposables);
            _audioSelection.OnAdd.Subscribe(_ => SetRightPanelTab(RightPanelTab.Audio)).AddTo(_disposables);
            return;
            
            void OpenLeft(ClickEvent _) => SetLeftPanelOpen(true);
            void CloseLeft(ClickEvent _) => SetLeftPanelOpen(false);
            void OpenRight(ClickEvent _) => SetRightPanelOpen(true);
            void CloseRight(ClickEvent _) => SetRightPanelOpen(false);
            void OpenBottom(ClickEvent _) => SetBottomPanelOpen(true);
            void CloseBottom(ClickEvent _) => SetBottomPanelOpen(false);
        }
        private void OnObjectSelectionAdd(ObjectId objectId)
        {
            if (!_knownSelectedObjects.Add(objectId)) return; // already known - a ReaffirmSelection ping, not a new selection
            SetRightPanelTab(RightPanelTab.Object);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            LeftPanelOpen.Dispose();
            RightPanelOpen.Dispose();
            BottomPanelOpen.Dispose();
            LeftTab.Dispose();
            RightTab.Dispose();
            BottomTab.Dispose();
            LevelSettingsActive.Dispose();
            EditorSettingsActive.Dispose();
            PanelsMinimized.Dispose();
        }

        public void Tick()
        {
            LeftPanelOpen.Value = _leftPanel.IsOpen;
            RightPanelOpen.Value = _rightPanel.IsOpen;
            BottomPanelOpen.Value = _bottomPanel.IsOpen;

            LeftTab.Value = (LeftPanelTab)_leftTabView.selectedTabIndex;
            RightTab.Value = (RightPanelTab)_rightTabView.selectedTabIndex;
            BottomTab.Value = (BottomPanelTab)_bottomTabView.selectedTabIndex;

            LevelSettingsActive.Value = _levelSettingsView.IsVisible;
            EditorSettingsActive.Value = _editorSettingsView.IsVisible;

            UpdateLoopRange();
        }

        // ==================== Panels ====================

        public void SetLeftPanelOpen(bool open) => SetPanelOpen(ref _leftPanel, open);
        public void SetRightPanelOpen(bool open) => SetPanelOpen(ref _rightPanel, open);
        public void SetBottomPanelOpen(bool open) => SetPanelOpen(ref _bottomPanel, open);
        private void SetPanelOpen(ref Panel panel, bool open)
        {
            if (open) panel.SetOpen(); else panel.SetClose();
            UpdatePanelSizes();
        }

        // ==================== Minimize all ====================

        public void ToggleMinimizeAllPanels()
        {
            if (PanelsMinimized.Value) RestoreAllPanels();
            else MinimizeAllPanels();
        }

        private void MinimizeAllPanels()
        {
            _savedLeftOpen = _leftPanel.IsOpen;
            _savedRightOpen = _rightPanel.IsOpen;
            _savedBottomOpen = _bottomPanel.IsOpen;

            SetLeftPanelOpen(false);
            SetRightPanelOpen(false);
            SetBottomPanelOpen(false);

            PanelsMinimized.Value = true;
        }

        private void RestoreAllPanels()
        {
            var noneWereOpen = !_savedLeftOpen && !_savedRightOpen && !_savedBottomOpen;

            SetLeftPanelOpen(noneWereOpen || _savedLeftOpen);
            SetRightPanelOpen(noneWereOpen || _savedRightOpen);
            SetBottomPanelOpen(noneWereOpen || _savedBottomOpen);

            PanelsMinimized.Value = false;
        }

        // ==================== Tabs ====================

        public void SetLeftPanelTab(LeftPanelTab tab) => SetTab(_leftTabView, ref _leftPanel, (int)tab);
        public void SetRightPanelTab(RightPanelTab tab) => SetTab(_rightTabView, ref _rightPanel, (int)tab);
        public void SetBottomPanelTab(BottomPanelTab tab) => SetTab(_bottomTabView, ref _bottomPanel, (int)tab);
        private void SetTab(TabView tabView, ref Panel panel, int index)
        {
            tabView.selectedTabIndex = index;
            if (panel.IsOpen) return;
            panel.SetOpen();
            UpdatePanelSizes();
        }

        private void UpdatePanelSizes()
        {
            var inputPercentSize = new float2(100f, 100f);
            if (_leftPanel.IsOpen) inputPercentSize.x -= _editorSettings.LeftWidthPercent;
            if (_rightPanel.IsOpen) inputPercentSize.x -= _editorSettings.RightWidthPercent;
            if (_bottomPanel.IsOpen) inputPercentSize.y -= _editorSettings.BottomHeightPercent;

            if (_leftPanel.OnOpenPanel != null) _leftPanel.OnOpenPanel.style.width =
                GetPercent(_leftPanel.IsOpen ? _editorSettings.LeftWidthPercent : 0f);
            if (_rightPanel.OnOpenPanel != null) _rightPanel.OnOpenPanel.style.width =
                GetPercent(_rightPanel.IsOpen ? _editorSettings.RightWidthPercent : 0f);
            if (_bottomPanel.OnOpenPanel != null) _bottomPanel.OnOpenPanel.style.height =
                GetPercent(_bottomPanel.IsOpen ? _editorSettings.BottomHeightPercent : 0f);
            
            _containerPanel.style.width = GetPercent(inputPercentSize.x);
            _previewPanel.style.height = GetPercent(inputPercentSize.y);
        }
        private static StyleLength GetPercent(float value) => new(new Length(value, LengthUnit.Percent));

        // ==================== Loop range ====================

        // Writes into PlayData, read back by PlayerService.ApplyLoop() (BH.Services.Root, a lower
        // layer that can't depend on GameEditor types directly - PlayData is the shared handoff
        // point both layers already touch). Local loop only engages with exactly one object OR
        // exactly one audio track selected (an unambiguous "the thing the author is looking at on
        // the Local timeline" - see LocalTimelineView's own IFrameBounds-based binding); any other
        // selection count/combination falls back to the whole-level Global range.
        private void UpdateLoopRange()
        {
            if (_gameData.Level == null)
            {
                _playData.loopRangeActive = false;
                return;
            }

            if (IsLocalTimelineActive && TryGetSingleSelectedBounds(out var bounds))
            {
                _playData.loopRangeActive = true;
                _playData.loopWraps = _editorSettings.LocalTimeLoop;
                _playData.loopStartFrame = bounds.Span.StartFrame;
                _playData.loopEndFrame = bounds.Span.EndFrame;
                return;
            }

            _playData.loopRangeActive = true;
            _playData.loopWraps = _editorSettings.GlobalTimeLoop;
            _playData.loopStartFrame = 0;
            _playData.loopEndFrame = _gameData.Level.Settings.FrameDuration;
        }
        private bool TryGetSingleSelectedBounds(out IFrameBounds bounds)
        {
            if (TryGetSingleSelectedObject(out var obj))
            {
                bounds = obj;
                return true;
            }
            if (TryGetSingleSelectedAudioTrack(out var track))
            {
                bounds = track;
                return true;
            }
            bounds = null;
            return false;
        }
        private bool TryGetSingleSelectedObject(out RectObject obj)
        {
            obj = null;
            if (_objectSelection.SelectedCount != 1) return false;

            using var ids = _objectSelection.SelectedIds.ToNativeArray(Allocator.Temp);
            // ActiveObjectScope, not the hardcoded level - while Prefab Mode is active, the
            // selected id is one of the TEMPLATE's own inner ids (see ObjectId's own doc comment:
            // ids are only unique within their own scope), which can numerically coincide with an
            // unrelated Level.Game object's id.
            return _gameData.ActiveObjectScope.Objects.TryGetValue(ids[0], out obj);
        }
        private bool TryGetSingleSelectedAudioTrack(out LevelTrack track)
        {
            track = null;
            if (_audioSelection.SelectedCount != 1) return false;

            AudioId audioId = default;
            foreach (var id in _audioSelection.SelectedIds) { audioId = id; break; }

            return _gameData.Level.Audio.Tracks.TryGetValue(audioId, out track);
        }

        private struct Panel
        {
            [CanBeNull] public VisualElement OnOpenPanel;
            [CanBeNull] public VisualElement OnClosePanel;
            [CanBeNull] public Button CloseButton;
            [CanBeNull] public Button OpenButton;
            public bool IsOpen;
            
            public Panel(VisualElement root, string onOpenPanelName, string onClosePanelName, string openButtonName, string closeButtonName)
            {
                OnOpenPanel = root.Q<VisualElement>(onOpenPanelName);
                OnClosePanel = root.Q<VisualElement>(onClosePanelName);
                OpenButton = root.Q<Button>(openButtonName);
                CloseButton = root.Q<Button>(closeButtonName);
                IsOpen = false;
            }

            public void SetOpen()
            {
                if (OnOpenPanel != null) OnOpenPanel.style.display = DisplayStyle.Flex;
                if (OnClosePanel != null) OnClosePanel.style.display = DisplayStyle.None;
                if (OpenButton != null) OpenButton.style.display = DisplayStyle.None;
                if (CloseButton != null) CloseButton.style.display = DisplayStyle.Flex;
                IsOpen = true;
            }
            public void SetClose()
            {
                if (OnOpenPanel != null) OnOpenPanel.style.display = DisplayStyle.None;
                if (OnClosePanel != null) OnClosePanel.style.display = DisplayStyle.Flex;
                if (OpenButton != null) OpenButton.style.display = DisplayStyle.Flex;
                if (CloseButton != null) CloseButton.style.display = DisplayStyle.None;
                IsOpen = false;
            }
        }
    }
}
