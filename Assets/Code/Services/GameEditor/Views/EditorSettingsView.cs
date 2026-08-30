using System;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Services.Shared.UI;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.Shared.Async;
using BH.Shared.Primitives;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.Views
{
    public class EditorSettingsView : ViewParent, ITickable
    {
        private readonly KeybindingsService _keybindings;
        private readonly PlayData _playData;
        private readonly EditorService _editorService;
        private readonly ScopeManager _scopeManager;
        private readonly FileSystemService _fileSystem;
        private readonly GameData _gameData;
        private readonly FileLoaderService _fileLoader;

        private readonly EditorLevelsView _levelsView;
        private readonly EditorCreateLevelView _createLevelView;

        private readonly Button _close;
        private readonly Button _quit;
        private readonly Button _openGameFolder;
        private readonly ButtonMaskGroupWrapper _buttonGroupWrapper;

        // The debounced settings write, SettingsView's own shape: a preference edited here lands in
        // the same settings.json, so it goes through the same DebounceSave + SettingsChanged pair
        // rather than writing the file per keystroke.
        private readonly AsyncRunner _settingsSaveRunner;

        private readonly BusyButtonView _quitBusy;

        private readonly CompositeDisposable _disposables;

        public EditorSettingsView(EditorLevelsView levelsView, EditorCreateLevelView createLevelView,
            UnsavedChangesView unsavedChangesView, CopyLevelView copyLevelView,
            KeybindingsService keybindings, PlayData playData, EditorService editorService,
            ScopeManager scopeManager, FileSystemService fileSystem, GameData gameData,
            FileLoaderService fileLoader, BusyGateService busy, VisualElement root) : base(root)
        {
            _keybindings = keybindings;
            _playData = playData;
            _editorService = editorService;
            _scopeManager = scopeManager;
            _fileSystem = fileSystem;
            _gameData = gameData;
            _fileLoader = fileLoader;

            _levelsView = levelsView;
            _createLevelView = createLevelView;

            AddChild(_levelsView);
            AddChild(_createLevelView);

            // Not held as a field - this screen never opens it. Both children do, through
            // `UnsavedChangesGuard`; the AddChild is only what runs its Initialize, the same way
            // every other unmanaged view here becomes live.
            AddChild(unsavedChangesView);

            // The same arrangement for the copy question the level browser asks about a level it may
            // not open. Without this AddChild the view is constructed and registered but never
            // Initialized - so its buttons carry their authored English and are wired to nothing,
            // which is exactly how it failed.
            AddChild(copyLevelView);

            _close = Root.Q<Button>("close");
            _quit = Root.Q<Button>("quit");
            _openGameFolder = Root.Q<Button>("open-game-folder");

            _settingsSaveRunner = new AsyncRunner(SaveSettings);

            var mask = new BitMask64(false, true);
            mask.Set(0, true);
            _buttonGroupWrapper = new ButtonMaskGroupWrapper(mask);

            // Quit saves on the way out, so it is a write button like any other - and this screen is a
            // sibling of the editor screen, which the editor's own blocking pass does not reach.
            _quitBusy = new BusyButtonView(busy, _quit);

            _disposables = new CompositeDisposable(8);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _close.SubscribeCallback<ClickEvent>(Close).AddTo(_disposables);
            _quit.SubscribeCallback<ClickEvent>(Quit).AddTo(_disposables);
            _quitBusy.Register().AddTo(_disposables);
            _openGameFolder.SubscribeCallback<ClickEvent>(OpenGameFolder).AddTo(_disposables);
            _openGameFolder.SetEnabled(PathUtils.CanOpenFolder);

            _settingsSaveRunner.AddTo(_disposables);

            _buttonGroupWrapper.Add(Root, "home", "home-view");
            _buttonGroupWrapper.Add(Root, "open-level", _levelsView);
            _buttonGroupWrapper.Add(Root, "create-level", _createLevelView);
            _buttonGroupWrapper.Add(Root, "community", "community-view");
            _buttonGroupWrapper.Add(Root, "guidelines", "guidelines-view");
            _buttonGroupWrapper.AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        public void Tick()
        {
            _levelsView.Tick();
        }

        private IDisposable _cancelDisposable;

        protected override void ShowImpl()
        {
            base.ShowImpl();

            if (_playData.levelInitialized)
            {
                _close.style.display = DisplayStyle.Flex;
                _cancelDisposable = _keybindings.SubscribeCancel(Close);
            }
            else
            {
                _close.style.display = DisplayStyle.None;
            }
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
        }

        // The hierarchy reads this live off GameData, so nothing has to be pushed at it - but the
        // tree is rebuilt from a composition signature that only moves when a frame is simulated,
        // and SettingsChanged is what tells a paused editor the filter itself changed.
        private async UniTask SaveSettings(CancellationToken token)
        {
            await _fileLoader.DebounceSave(BasePathType.PersistentData, FileNames.SettingsFileName,
                _gameData.Settings, token: token);

            _gameData.SettingsChanged();
        }

        private void Close()
        {
            Hide();
        }

        private void Close(ClickEvent evt)
        {
            Hide();
        }

        private async void Quit(ClickEvent evt)
        {
            await _editorService.Save();
            _scopeManager.Load("Menu");
        }

        // The game's own folder - settings.json, levels/, resources/ - the same place Settings'
        // "Open Game Folder" opens. Reachable from here because this screen is where an author
        // without a level open already is, and Level Settings' own button is scoped to one level.
        private void OpenGameFolder(ClickEvent evt)
        {
            _fileSystem.OpenFolder(PathUtils.GetSaveRootDirectoryInfo().FullName);
        }
    }
}