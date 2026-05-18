using System.Threading;
using BHSDK.Models;
using Core.Services;
using Core.Utils;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Services.Menu.Views
{
    public class SettingsView : View
    {
        private readonly Core.Game _game;
        private readonly FileLoaderService _fileLoader;

        private readonly Button _back;
        private readonly Button _reset;
        private readonly ToggleButtonGroup _navigation;
        private readonly ScrollView _content;
        
        private readonly SettingsValues _values;
        
        public SettingsView(VisualElement root, Core.Game game, FileLoaderService fileLoader) : base(root)
        {
            _game = game;
            _fileLoader = fileLoader;

            _back = Root.Q<Button>("back");
            _reset = Root.Q<Button>("reset");
            _navigation = Root.Q<ToggleButtonGroup>("navigation");
            _content = Root.Q<ScrollView>("content");
            
            _values = new SettingsValues(game, Root);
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
            _game.Settings = new UserSettings();
            _values.Push();
        }

        private CancellationTokenSource _saveTokenSource;
        private void OnAnyChanged()
        {
            _saveTokenSource?.Cancel();
            _saveTokenSource = new CancellationTokenSource();
            
            _fileLoader.DebounceSave(Directories.SettingsPath,
                _game.Settings, token: _saveTokenSource.Token).Forget();
        }
    }
}