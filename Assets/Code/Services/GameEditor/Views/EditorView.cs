using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Shared.Views;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Views
{
    public class EditorView : View
    {
        private readonly EditorSettings _editorSettings;
        
        private readonly Button _settingsLevel;
        private readonly Button _settingsEditor;
        private readonly Button _settings;
        private readonly Button _undo;
        private readonly Button _redo;

        private readonly VisualElement _containerPanel;
        private readonly VisualElement _inputPanel;
        private Panel _leftPanel;
        private Panel _rightPanel;
        private Panel _bottomPanel;

        private readonly FreeDragCameraView _cameraView;
        private readonly CompositeDisposable _disposables;
        
        public EditorView(Camera camera, CameraDragViewportSettings settings, EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _editorSettings = editorSettings;
            
            _settingsLevel = root.Q<Button>("level-settings");
            _settingsEditor = root.Q<Button>("editor-settings");
            _settings = root.Q<Button>("settings");
            _undo = root.Q<Button>("undo");
            _redo = root.Q<Button>("redo");
            
            _containerPanel = Root.Q<VisualElement>("container-panel");
            _inputPanel = Root.Q<VisualElement>("input-panel");
            _leftPanel = new Panel(Root, "left-panel", "left-panel-open", "left-panel-close");
            _rightPanel = new Panel(Root, "right-panel", "right-panel-open", "right-panel-close");
            _bottomPanel = new Panel(Root, "bottom-panel", "bottom-panel-open", "bottom-panel-close");
            
            _disposables = new CompositeDisposable(8);
            _cameraView = new FreeDragCameraView(camera, settings, _inputPanel);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            
            _settingsLevel.SubscribeCallback<ClickEvent>(OnSettingsLevelClicked).AddTo(_disposables);
            _settingsEditor.SubscribeCallback<ClickEvent>(OnSettingsEditorClicked).AddTo(_disposables);
            _settings.SubscribeCallback<ClickEvent>(OnSettingsClicked).AddTo(_disposables);
            _undo.SubscribeCallback<ClickEvent>(OnUndoClicked).AddTo(_disposables);
            _redo.SubscribeCallback<ClickEvent>(OnRedoClicked).AddTo(_disposables);
            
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
            
            _cameraView.Initialize();
            return;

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
            _cameraView.Dispose();
            _disposables.Dispose();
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
            Debug.Log("Undo");
        }
        private void OnRedoClicked(ClickEvent evt)
        {
            Debug.Log("Redo");
        }

        private void UpdatePanels()
        {
            var inputPercentSize = new float2(100f, 100f);
            if (_leftPanel.IsOpen) inputPercentSize.x -= _editorSettings.LeftWidthPercent;
            if (_rightPanel.IsOpen) inputPercentSize.x -= _editorSettings.RightWidthPercent;
            if (_bottomPanel.IsOpen) inputPercentSize.y -= _editorSettings.BottomHeightPercent;
            
            _leftPanel.Container.style.width = GetPercent(_leftPanel.IsOpen ? _editorSettings.LeftWidthPercent : 0f);
            _rightPanel.Container.style.width = GetPercent(_rightPanel.IsOpen ? _editorSettings.RightWidthPercent : 0f);
            _bottomPanel.Container.style.height = GetPercent(_bottomPanel.IsOpen ? _editorSettings.BottomHeightPercent : 0f);
            _containerPanel.style.width = GetPercent(inputPercentSize.x);
            _inputPanel.style.height = GetPercent(inputPercentSize.y);
        }

        private static StyleLength GetPercent(float value) => new(new Length(value, LengthUnit.Percent));

        private struct Panel
        {
            public VisualElement Container;
            public Button OpenButton;
            public Button CloseButton;
            public bool IsOpen;

            public Panel(VisualElement root, string panelName, string panelNameOpen, string panelNameClose)
            {
                Container = root.Q<VisualElement>(panelName);
                OpenButton = root.Q<Button>(panelNameOpen);
                CloseButton = root.Q<Button>(panelNameClose);
                IsOpen = false;
            }

            public void SetToggle()
            {
                if (IsOpen) SetOpen();
                else SetClose();
            }
            public void SetOpen()
            {
                OpenButton.style.display = DisplayStyle.None;
                CloseButton.style.display = DisplayStyle.Flex;
                IsOpen = true;
            }
            public void SetClose()
            {
                OpenButton.style.display = DisplayStyle.Flex;
                CloseButton.style.display = DisplayStyle.None;
                IsOpen = false;
            }
        }
    }
}