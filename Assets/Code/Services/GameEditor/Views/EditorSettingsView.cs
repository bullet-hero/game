using BH.Services.Shared.Storage;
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
        private readonly UnsavedChangesGuard _unsavedChanges;
        private readonly ScopeManager _scopeManager;
        private readonly FileSystemService _fileSystem;
        private readonly GameData _gameData;
        private readonly FileLoaderService _fileLoader;

        private readonly EditorLevelsView _levelsView;
        private readonly EditorCreateLevelView _createLevelView;

        private readonly LibraryView _libraryView;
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
            LibraryView libraryView,
            CopyLevelView copyLevelView, UnsavedChangesGuard unsavedChanges,
            KeybindingsService keybindings, PlayData playData,
            ScopeManager scopeManager, FileSystemService fileSystem, GameData gameData,
            FileLoaderService fileLoader, BusyGateService busy, VisualElement root) : base(root)
        {
            _keybindings = keybindings;
            _playData = playData;
            _unsavedChanges = unsavedChanges;
            _scopeManager = scopeManager;
            _fileSystem = fileSystem;
            _gameData = gameData;
            _fileLoader = fileLoader;

            _levelsView = levelsView;
            _createLevelView = createLevelView;

            AddChild(_levelsView);
            AddChild(_createLevelView);
            _libraryView = libraryView;
            AddChild(_libraryView);

            // `UnsavedChangesView` used to be adopted here and no longer is: its element moved up to
            // `EditorRoot.uxml` so every screen could ask it, and `EditorView` adopts it there - the
            // same place `DangerousActionView` is adopted, and for the same reason.

            // The copy question the level browser asks about a level it may not open stays here,
            // since that browser is this screen's own child. Without this AddChild the view is
            // constructed and registered but never Initialized - so its buttons carry their authored
            // English and are wired to nothing, which is exactly how it failed.
            AddChild(copyLevelView);

            _close = Root.Q<Button>("close");
            _quit = Root.Q<Button>("quit");
            _openGameFolder = Root.Q<Button>("open-game-folder");

            _settingsSaveRunner = new AsyncRunner(SaveSettings);

            // Nothing starts open. Which tab does is decided by NAME after the group is built
            // (InitializeImpl), never by a bit here - a bit is a registration index, and the index
            // moved the moment the Home button stopped being registered.
            _buttonGroupWrapper = new ButtonMaskGroupWrapper(new BitMask64(false, true));

            // Quit MAY save on the way out, so it is a write button like any other - and this screen
            // is a sibling of the editor screen, which the editor's own blocking pass does not reach.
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

            // No `home` entry: that button is `display: none` in EditorSettingsScreen.uxml and its
            // view was never filled, so registering it would wire a tab nothing can reach. The uxml
            // carries the note on bringing both halves back.
            _buttonGroupWrapper.Add(Root, "open-level", _levelsView);
            _buttonGroupWrapper.Add(Root, "create-level", _createLevelView);
            _buttonGroupWrapper.Add(Root, "community", "community-view");
            _buttonGroupWrapper.Add(Root, "library", _libraryView);
            _buttonGroupWrapper.AddTo(_disposables);

            // The starting tab, opened here rather than seeded as a bit on the mask: `Open` addresses
            // it by the name the uxml gives it, so reordering the three Adds above cannot silently
            // change which one the editor opens on. It runs after every Add because the group has to
            // hold the entry before it can be opened, and after `base.InitializeImpl` (top of this
            // method) because opening it Shows a child view that must already be initialized.
            _buttonGroupWrapper.Open(Root, "open-level");
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        public void Tick()
        {
            if (!IsVisible) return;
            _levelsView.Tick();
        }

        private IDisposable _cancelDisposable;

        // A whole screen that is closed for most of a session - see Docs/Plans/UI_PANEL_COST_PLAN.md.
        protected override bool DetachWhenHidden => true;

        // One of EditorRoot.uxml's three base screens, and the modals beside them are only above them
        // while this holds - see ViewStackOrder.
        protected override ViewStackOrder StackOrderOnShow => ViewStackOrder.Back;

        protected override void ShowImpl()
        {
            base.ShowImpl();

            if (_playData.levelInitialized)
            {
                _close.style.display = DisplayStyle.Flex;
                _cancelDisposable = _keybindings.SubscribeCancelWindow(Close);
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

        // QUIT USED TO SAVE SILENTLY. Leaving for the menu is not a save, and an author who meant to
        // walk away from an experiment had it written to disk for them; the same press with the
        // opposite intent had no way to say so. It asks now, with all three answers - unlike Play,
        // Discard here really does throw the edits away and nothing re-reads them later.
        private async void Quit(ClickEvent evt)
        {
            if (!await _unsavedChanges.ConfirmReplaceAsync(default)) return;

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