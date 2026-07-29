using System;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.Services.Shared;
using BH.Services.Shared.Utils;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views
{
    public class SettingsView : View
    {
        private readonly KeybindingsService _keybindings;
        private readonly GameData _gameData;
        private readonly FileLoaderService _fileLoader;

        private readonly Button _back;
        private readonly Button _reset;
        private readonly ToggleButtonGroup _navigation;
        private readonly ScrollView _content;
        
        private readonly SettingsValues _values;
        private readonly AsyncRunner _anyChangedRunner;

        private readonly CompositeDisposable _disposables;
        
        public SettingsView(KeybindingsService keybindings, GameData gameData,
            FileLoaderService fileLoader, VisualElement root) : base(root)
        {
            _keybindings = keybindings;
            _gameData = gameData;
            _fileLoader = fileLoader;

            _back = Root.Q<Button>("back");
            _reset = Root.Q<Button>("reset");
            _navigation = Root.Q<ToggleButtonGroup>("navigation");
            _content = Root.Q<ScrollView>("content");
            
            _values = new SettingsValues(gameData, Root);
            _anyChangedRunner = new AsyncRunner(OnAnyChanged);

            _disposables = new CompositeDisposable(4);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            
            _back.SubscribeCallback<ClickEvent>(Close).AddTo(_disposables);
            _reset.SubscribeCallback<ClickEvent>(Reset).AddTo(_disposables);
            
            _values.Push();
            _values.Register();
            _values.AddTo(_disposables);
            _values.OnAnyChanged.Subscribe(_ => _anyChangedRunner.CallAsync()).AddTo(_disposables);
            _anyChangedRunner.AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        private IDisposable _cancelDisposable;
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancel(Close);
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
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

        private async UniTask OnAnyChanged(CancellationToken token)
        {
            await _fileLoader.DebounceSave(BasePathType.PersistentData, FileNames.SettingsFileName,
                _gameData.Settings, token: token);
            
            _gameData.SettingsChanged();
        }
    }
}