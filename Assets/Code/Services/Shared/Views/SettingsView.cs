using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.Services.Shared.Utils;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Views
{
    public class SettingsView : View
    {
        private readonly GameData _gameData;
        private readonly FileLoaderService _fileLoader;

        private readonly Button _back;
        private readonly Button _reset;
        private readonly ToggleButtonGroup _navigation;
        private readonly ScrollView _content;
        
        private readonly SettingsValues _values;
        
        public SettingsView(VisualElement root, GameData gameData, FileLoaderService fileLoader) : base(root)
        {
            _gameData = gameData;
            _fileLoader = fileLoader;

            _back = Root.Q<Button>("back");
            _reset = Root.Q<Button>("reset");
            _navigation = Root.Q<ToggleButtonGroup>("navigation");
            _content = Root.Q<ScrollView>("content");
            
            _values = new SettingsValues(gameData, Root);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _back.RegisterCallback<ClickEvent>(Close);
            _reset.RegisterCallback<ClickEvent>(Reset);
            _values.OnAnyChanged += OnAnyChanged;
            _values.Push();
            _values.Register();
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _values.Unregister();
            _values.OnAnyChanged -= OnAnyChanged;
            _back.UnregisterCallback<ClickEvent>(Close);
            _reset.UnregisterCallback<ClickEvent>(Reset);
        }

        private static readonly InputAction CancelAction = InputSystem.actions.FindAction("Cancel");
        
        protected override void ShowImpl()
        {
            base.ShowImpl();
            CancelAction.performed += Close;
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            CancelAction.performed -= Close;
        }

        private void Close(InputAction.CallbackContext ctx)
        {
            Manager.Back();
        }
        private void Close(ClickEvent e)
        {
            Manager.Back();
        }
        private void Reset(ClickEvent e)
        {
            _gameData.Settings.Reset();
            _values.Push();
        }

        private CancellationTokenSource _saveTokenSource;
        private async void OnAnyChanged()
        {
            _saveTokenSource?.Cancel();
            _saveTokenSource = new CancellationTokenSource();
            
            await _fileLoader.DebounceSave(BasePathType.PersistentData, FileNames.SettingsFileName,
                _gameData.Settings, token: _saveTokenSource.Token);
            
            _gameData.SettingsChanged();
        }
    }
}