using BH.GameEditor;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.GamePlayer;
using BH.Services.GameEditor.Inspector;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.InspectorKey;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.UI;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Services.Shared.Views;
using BH.Shared.Extensions;
using BH.Shared.Utils;
using SimpleUITK;
using UniRx;
using Unity.Mathematics;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.Views
{
    public class EditorView : ViewParent, ITickable
    {
        private readonly GameData _gameData;
        private readonly PlayerService _playerService;
        private readonly PlayData _playData;
        private readonly EditorService _editorService;
        private readonly LevelEditor _editor;
        private readonly UserLogger _logger;
        private readonly LevelPlayer _player;
        private readonly OperationBuffer _operationBuffer;
        private readonly OperationPool _operationPool;
        private readonly EditorSettings _editorSettings;
        
        private readonly Button _settingsLevel;
        private readonly Button _settingsEditor;
        private readonly Button _settings;
        
        private readonly Button _undo;
        private readonly Button _redo;
        private readonly Button _save;
        private readonly Button _copy;
        private readonly Button _paste;
        private readonly Button _camera;
        private readonly Button _search;
        
        private readonly Button _addTexture;
        private readonly Button _addEffect;
        private readonly Button _addText;
        private readonly Button _addRect;
        
        private readonly FrameLabelField _frameLabelField;
        private readonly SpeedLabelField _speedLabelField;
        private readonly ToggleImageButtonWrapper _playButton;
        private readonly Slider _timelineProgress;

        private readonly EditorInputCameraView _editorInputCameraView;

        private readonly VisualElement _containerPanel;
        private readonly VisualElement _previewPanel;
        private Panel _leftPanel;
        private Panel _rightPanel;
        private Panel _bottomPanel;

        private readonly KeySelectionService _keySelection;
        private readonly KeybindingsService _keybindings;

        private readonly CompositeDisposable _disposables;

        public EditorView(LogView logView, EditorInputCameraView editorInputCameraView,
            NotificationView notificationView, FrameHierarchyView frameHierarchyView,
            GlobalTimelineView globalTimelineView, LocalTimelineView localTimelineView,
            InspectorView inspectorView, InspectorKeyView inspectorKeyView,
            ParentSelectorView parentSelectorView, TextureSelectorView textureSelectorView,
            ColliderSelectorView colliderSelectorView, EaseSelectorView easeSelectorView,
            KeySelectionService keySelection, KeybindingsService keybindings,
            GameData gameData, PlayerService playerService, PlayData playData,
            EditorService editorService, LevelEditor editor, UserLogger logger,
            LevelPlayer player, OperationBuffer operationBuffer, OperationPool operationPool,
            EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _playerService = playerService;
            _playData = playData;
            _editorService = editorService;
            _editor = editor;
            _logger = logger;
            _player = player;
            _operationBuffer = operationBuffer;
            _operationPool = operationPool;
            _editorSettings = editorSettings;
            _keySelection = keySelection;
            _keybindings = keybindings;
            
            _settingsLevel = root.Q<Button>("level-settings");
            _settingsEditor = root.Q<Button>("editor-settings");
            _settings = root.Q<Button>("settings");
            
            _undo = root.Q<Button>("undo");
            _redo = root.Q<Button>("redo");
            _save = root.Q<Button>("save");
            _copy = root.Q<Button>("copy");
            _paste = root.Q<Button>("paste");
            _camera = root.Q<Button>("camera");
            _search = root.Q<Button>("search");
            
            _addTexture = root.Q<Button>("add-texture");
            _addEffect = root.Q<Button>("add-effect");
            _addText = root.Q<Button>("add-text");
            _addRect = root.Q<Button>("add-rect");
            
            _playButton = new ToggleImageButtonWrapper(root.Q<Button>("toggle-play"), _editorSettings.PlayEnable, _editorSettings.PlayDisable);
            _timelineProgress = root.Q<Slider>("timeline-progress");
            _frameLabelField = new FrameLabelField(root.Q<Label>("time-label"), playerService);
            _speedLabelField = new SpeedLabelField(root.Q<Label>("speed-label"),
                root.Q<Button>("left-speed-move"), root.Q<Button>("right-speed-move"));
            
            _containerPanel = Root.Q<VisualElement>("container-panel");
            _previewPanel = Root.Q<VisualElement>("preview-panel");
            _leftPanel = new Panel(Root, "left-panel", "left-panel-open",
                "left-panel-open", "left-panel-close");
            _rightPanel = new Panel(Root, "right-panel", "right-panel-open",
                "right-panel-open", "right-panel-close");
            _bottomPanel = new Panel(Root, "bottom-panel", "timeline-panel",
                "bottom-panel-open", "bottom-panel-close");

            _editorInputCameraView = editorInputCameraView;

            AddChild(logView);
            AddChild(_editorInputCameraView);
            AddChild(notificationView);

            AddChild(frameHierarchyView);

            AddChild(globalTimelineView);
            AddChild(localTimelineView);

            AddChild(inspectorView);
            AddChild(inspectorKeyView);

            AddChild(parentSelectorView);
            AddChild(textureSelectorView);
            AddChild(colliderSelectorView);
            AddChild(easeSelectorView);

            _disposables = new CompositeDisposable(32);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            
            _settingsLevel.SubscribeCallback<ClickEvent>(OnSettingsLevelClicked).AddTo(_disposables);
            _settingsEditor.SubscribeCallback<ClickEvent>(OnSettingsEditorClicked).AddTo(_disposables);
            _settings.SubscribeCallback<ClickEvent>(OnSettingsClicked).AddTo(_disposables);
            
            _undo.SubscribeCallback<ClickEvent>(OnUndoClicked).AddTo(_disposables);
            _redo.SubscribeCallback<ClickEvent>(OnRedoClicked).AddTo(_disposables);
            _save.SubscribeCallback<ClickEvent>(OnSaveClicked).AddTo(_disposables);
            _copy.SubscribeCallback<ClickEvent>(OnCopyClicked).AddTo(_disposables);
            _paste.SubscribeCallback<ClickEvent>(OnPasteClicked).AddTo(_disposables);
            _camera.SubscribeCallback<ClickEvent>(OnCameraClicked).AddTo(_disposables);
            _search.SubscribeCallback<ClickEvent>(OnSearchClicked).AddTo(_disposables);
            
            _addTexture.SubscribeCallback<ClickEvent>(OnAddTexture).AddTo(_disposables);
            _addEffect.SubscribeCallback<ClickEvent>(OnAddEffect).AddTo(_disposables);
            _addText.SubscribeCallback<ClickEvent>(OnAddText).AddTo(_disposables);
            _addRect.SubscribeCallback<ClickEvent>(OnAddRect).AddTo(_disposables);

            _frameLabelField.Initialize();
            _disposables.Add(_frameLabelField);
            _frameLabelField.Frame.Subscribe(SetFrame).AddTo(_disposables);
            
            _speedLabelField.Initialize();
            _disposables.Add(_speedLabelField);
            _speedLabelField.Speed.Subscribe(SetSpeed).AddTo(_disposables);
            
            _playButton.Register().AddTo(_disposables);
            _playButton.Value.Subscribe(SetPlay).AddTo(_disposables);
            _timelineProgress.SubscribeCallbackValue(SetTimelineProgress).AddTo(_disposables);
            
            _leftPanel.OpenButton.SubscribeCallback<ClickEvent>(LeftOpen).AddTo(_disposables);
            _leftPanel.CloseButton.SubscribeCallback<ClickEvent>(LeftClose).AddTo(_disposables);
            _rightPanel.OpenButton.SubscribeCallback<ClickEvent>(RightOpen).AddTo(_disposables);
            _rightPanel.CloseButton.SubscribeCallback<ClickEvent>(RightClose).AddTo(_disposables);
            _bottomPanel.OpenButton.SubscribeCallback<ClickEvent>(BottomOpen).AddTo(_disposables);
            _bottomPanel.CloseButton.SubscribeCallback<ClickEvent>(BottomClose).AddTo(_disposables);
            
            _leftPanel.SetClose();
            _rightPanel.SetClose();
            _bottomPanel.SetClose();
            UpdatePanels();
            
            _operationBuffer.BufferUpdated.Subscribe(_ => UpdateUndoRedoDirty()).AddTo(_disposables);
            UpdateUndoRedoDirty();

            _keybindings.SubscribeSpace(OnSpacePerformed).AddTo(_disposables);
            return;
            
            void SetTimelineProgress(ChangeEvent<float> progress)
            {
                if (!_playData.levelInitialized) return;
                _playData.timeLevel = progress.newValue * _playerService.SecondsLength;
            }
            void SetFrame(int frame)
            {
                if (!_playData.levelInitialized) return;
                _playData.timeLevel = FrameUtils.ToTime(frame, _playerService.Framerate);
            }
            void SetPlay(bool value) => _playData.playLevel = value;
            void SetSpeed(float speed) => _playData.speedModifier = speed;

            void LeftOpen(ClickEvent evt) { _leftPanel.SetOpen(); UpdatePanels(); }
            void LeftClose(ClickEvent evt) { _leftPanel.SetClose(); UpdatePanels(); }
            void RightOpen(ClickEvent evt) { _rightPanel.SetOpen(); UpdatePanels(); }
            void RightClose(ClickEvent evt) { _rightPanel.SetClose(); UpdatePanels(); }
            void BottomOpen(ClickEvent evt) { _bottomPanel.SetOpen(); UpdatePanels(); }
            void BottomClose(ClickEvent evt) { _bottomPanel.SetClose(); UpdatePanels(); }
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        public void Tick()
        {
            if (!_gameData.ValidLevel) return;
            _playButton.Value.Value = _playData.playLevel;
            _timelineProgress.SetValueWithoutNotify(_playerService.GetLevelProgress());
            _frameLabelField.SetFrame(_playData.frameLevel);
            _speedLabelField.SetSpeed(_playData.speedModifier);
        }

        // Toggles the same reactive Value the play button itself drives (see _playButton.Value
        // .Subscribe(SetPlay) above) rather than writing _playData.playLevel directly, so the
        // button's own visual state updates immediately instead of waiting for the next Tick().
        private void OnSpacePerformed(InputAction.CallbackContext ctx)
        {
            if (!_gameData.ValidLevel) return;
            // Space is a raw InputSystem action, not routed through UI Toolkit focus - without this
            // guard, typing a space while renaming an object/editing a text field also toggles play.
            if (UIFocusUtils.IsEditingText(Root)) return;

            _playButton.Value.Value = !_playButton.Value.Value;
        }

        private void OnSettingsLevelClicked(ClickEvent evt)
        {
            Manager.Show<LevelSettingsView>();
        }
        private void OnSettingsEditorClicked(ClickEvent evt)
        {
            Manager.Show<EditorSettingsView>();
        }
        private void OnSettingsClicked(ClickEvent evt)
        {
            Manager.Show<SettingsView>();
        }
        private void OnUndoClicked(ClickEvent evt)
        {
            var operation = _editor.Undo(_gameData);
            _logger.Info($"Undo {operation.OperationNameKey}"); // TODO translate
        }
        private void OnRedoClicked(ClickEvent evt)
        {
            var operation = _editor.Redo(_gameData);
            _logger.Info($"Redo {operation.OperationNameKey}"); // TODO translate
        }
        private async void OnSaveClicked(ClickEvent evt)
        {
            await _editorService.Save();
            _operationBuffer.ResetDirty();
        }
        
        private void OnCopyClicked(ClickEvent evt)
        {
            _logger.Debug($"TODO Copy");
        }
        private void OnPasteClicked(ClickEvent evt)
        {
            _logger.Debug($"TODO Paste");
        }
        private void OnCameraClicked(ClickEvent evt)
        {
            var cameraTransform = _player.LevelFrameState.FrameInstances.CameraTransform;
            _editorInputCameraView.FocusCamera(cameraTransform);
        }
        private void OnSearchClicked(ClickEvent evt)
        {
            _logger.Debug($"TODO Search");
        }
        
        private void OnAddTexture(ClickEvent evt)
        {
            var operation = _operationPool.Get<OpLevelCreateTextureObject>();
            operation.Init(_playData.frameLevel); // TODO add parentId when add selection system
            _editor.Execute(operation, _gameData);
        }
        private void OnAddEffect(ClickEvent evt)
        {
            var operation = _operationPool.Get<OpLevelCreateEffectObject>();
            operation.Init(_playData.frameLevel); // TODO add parentId when add selection system
            _editor.Execute(operation, _gameData);
        }
        private void OnAddText(ClickEvent evt)
        {
            var operation = _operationPool.Get<OpLevelCreateTextObject>();
            operation.Init(_playData.frameLevel); // TODO add parentId when add selection system
            _editor.Execute(operation, _gameData);
        }
        private void OnAddRect(ClickEvent evt)
        {
            var operation = _operationPool.Get<OpLevelCreateRectObject>();
            operation.Init(_playData.frameLevel); // TODO add parentId when add selection system
            _editor.Execute(operation, _gameData);
        }

        private void UpdatePanels()
        {
            var inputPercentSize = new float2(100f, 100f);
            if (_leftPanel.IsOpen) inputPercentSize.x -= _editorSettings.LeftWidthPercent;
            if (_rightPanel.IsOpen) inputPercentSize.x -= _editorSettings.RightWidthPercent;
            if (_bottomPanel.IsOpen) inputPercentSize.y -= _editorSettings.BottomHeightPercent;
            
            _leftPanel.OnOpenPanel.style.width = GetPercent(_leftPanel.IsOpen ? _editorSettings.LeftWidthPercent : 0f);
            _rightPanel.OnOpenPanel.style.width = GetPercent(_rightPanel.IsOpen ? _editorSettings.RightWidthPercent : 0f);
            _bottomPanel.OnOpenPanel.style.height = GetPercent(_bottomPanel.IsOpen ? _editorSettings.BottomHeightPercent : 0f);
            _containerPanel.style.width = GetPercent(inputPercentSize.x);
            _previewPanel.style.height = GetPercent(inputPercentSize.y);
        }
        private void UpdateUndoRedoDirty()
        {
            _undo.SetEnabled(_operationBuffer.CanUndo);
            _redo.SetEnabled(_operationBuffer.CanRedo);
            _save.SetEnabled(_operationBuffer.IsDirty);
        }

        private static StyleLength GetPercent(float value) => new(new Length(value, LengthUnit.Percent));

        private struct Panel
        {
            public VisualElement OnOpenPanel;
            public VisualElement OnClosePanel;
            public Button CloseButton;
            public Button OpenButton;
            public bool IsOpen;

            public Panel(VisualElement root, string onOpenPanelName, string onClosePanelName, string openButtonName, string closeButtonName)
            {
                OnOpenPanel = root.Q<VisualElement>(onOpenPanelName);
                OnClosePanel = root.Q<VisualElement>(onClosePanelName);
                OpenButton = root.Q<Button>(openButtonName);
                CloseButton = root.Q<Button>(closeButtonName);
                IsOpen = false;
            }

            public void SetToggle()
            {
                if (IsOpen) SetOpen();
                else SetClose();
            }
            public void SetOpen()
            {
                OnOpenPanel.style.display = DisplayStyle.Flex;
                OnClosePanel.style.display = DisplayStyle.None;
                OpenButton.style.display = DisplayStyle.None;
                CloseButton.style.display = DisplayStyle.Flex;
                IsOpen = true;
            }
            public void SetClose()
            {
                OnOpenPanel.style.display = DisplayStyle.None;
                OnClosePanel.style.display = DisplayStyle.Flex;
                OpenButton.style.display = DisplayStyle.Flex;
                CloseButton.style.display = DisplayStyle.None;
                IsOpen = false;
            }
        }
    }
}