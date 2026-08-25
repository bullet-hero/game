using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Services;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class EditorLevelsView : View, ITickable
    {
        private readonly GameData _gameData;
        private readonly LocalizationService _localization;
        private readonly EditorSettings _editorSettings;
        private readonly ViewManager _manager;
        private readonly LevelsCache _levelsCache;
        private readonly EditorService _editorService;
        private readonly LevelProtectionService _protection;
        private readonly LevelPassphraseView _passphrase;
        private readonly LocalizationService _localizationForPrompt;

        private readonly BusyGateService _busy;
        private readonly UnsavedChangesGuard _unsavedChanges;

        private readonly AsyncRunner _levelsExplorerFetchRunner;
        private readonly AsyncRunner<LevelMetaInfo> _loadLevelRunner;

        private readonly TextField _search;
        private readonly LoadingImageView _loadingImageView;
        private readonly ListView _listView;

        private readonly CompositeDisposable _disposables;

        public EditorLevelsView(GameData gameData, EditorSettings editorSettings, ViewManager manager,
            LevelsExplorer levelsExplorer, LevelsCache levelsCache, EditorService editorService,
            LevelProtectionService protection, LocalizationService localization, BusyGateService busy,
            UnsavedChangesGuard unsavedChanges, VisualElement root)
            : base(root)
        {
            _busy = busy;
            _unsavedChanges = unsavedChanges;
            _localization = localization;
            _localizationForPrompt = localization;
            _protection = protection;
            _passphrase = new LevelPassphraseView(root.Q<VisualElement>("level-passphrase"));
            _gameData = gameData;
            _editorSettings = editorSettings;
            _manager = manager;
            _levelsCache = levelsCache;
            _editorService = editorService;

            _levelsExplorerFetchRunner = new AsyncRunner(levelsExplorer.Fetch);
            _loadLevelRunner = new AsyncRunner<LevelMetaInfo>(LoadLevel);

            _search = Root.Q<TextField>("search");
            _loadingImageView = new LoadingImageView(root.Q("loading-image"));
            _listView = Root.Q<ListView>("content");

            _listView.makeItem = MakeItem;
            _listView.bindItem = BindItem;
            _listView.itemsSource = _levelsCache.List;
            _listView.selectionType = SelectionType.Single;
            _listView.itemsChosen += ListViewOnItemsChosen;

            _disposables = new CompositeDisposable(4);
        }

        private VisualElement MakeItem() => _editorSettings.Templates.LevelPreview.Instantiate();

        private void BindItem(VisualElement element, int index)
        {
            var logo = element.Q<Image>("logo");
            var label = element.Q<Label>("label");
            var description = element.Q<Label>("description");

            var info = _levelsCache.List[index];
            logo.image = info.Logo;
            label.text = _localization.Resolve(info.Meta.LevelName);
            description.text = _localization.Resolve(info.Meta.LevelDescription);

            // A glyph rather than a word: metadata is never encrypted, so the card is complete
            // either way, and this only says which of them will ask for something.
            element.Q<Label>("lock").text = info.LevelProtected ? LockGlyph : string.Empty;
        }

        private void ListViewOnItemsChosen(IEnumerable<object> selectedItems)
        {
            var item = selectedItems.FirstOrDefault(obj => obj is LevelMetaInfo info && info.IsValid());
            if (item == null) return;

            var info = (LevelMetaInfo)item;
            _loadLevelRunner.CallAsync(info);
        }

        private const string LockGlyph = "🔒";

        // ASKED BEFORE THE LOAD, NEVER DURING IT: the passphrase is cached first, so everything
        // downstream opens the level without knowing it was protected. A declined prompt leaves the
        // browser exactly as it was.
        //
        // A cached passphrase that turns out WRONG is forgotten rather than kept, so the next click
        // asks again instead of failing forever against an answer the author has already corrected.
        private async UniTask LoadLevel(LevelMetaInfo info, CancellationToken token)
        {
            // Both asked BEFORE the passphrase prompt, and in this order: a load that is going to be
            // refused must not ask for a password first, and neither must one the author is about to
            // call off because the level they have open is not saved.
            if (_busy.IsBusy) return;
            if (!await _unsavedChanges.ConfirmReplaceAsync(token)) return;

            if (!await EnsurePassphrase(info, token)) return;

            await _editorService.LoadLevelAsync(info, token);

            if (_editorService.LastLoadResult == ProtectedLoadResult.WrongPassphrase)
            {
                _protection.Forget(info.Meta.LevelId);
                return;
            }

            if (_editorService.LastLoadResult != ProtectedLoadResult.Ok) return;

            _manager.Hide<EditorSettingsView>();
        }

        private async UniTask<bool> EnsurePassphrase(LevelMetaInfo info, CancellationToken token)
        {
            if (!info.LevelProtected) return true;
            if (_protection.Has(info.Meta.LevelId)) return true;

            var name = _localizationForPrompt.Resolve(info.Meta.LevelName);
            var typed = await _passphrase.AskAsync(name, string.Empty, token);
            if (typed == null) return false;

            _protection.Set(info.Meta.LevelId, typed);
            return true;
        }

        private void LevelsCacheOnEntriesUpdated()
        {
            if (_levelsCache.List.Count == 0)
                _loadingImageView.Show();
            else _loadingImageView.Hide();

            _listView.RefreshItems();
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _search.SubscribeCallbackValue(SearchTextChanged).AddTo(_disposables);

            // The browser has no button to grey out - a level is opened by choosing a ROW - so the
            // whole list is what follows the busy slot. `EditorService.LoadLevelAsync` already refuses
            // while something else is writing, but a refusal the author cannot see reads as a browser
            // that stopped working.
            _busy.Changed.Subscribe(busy => _listView.SetEnabled(!busy)).AddTo(_disposables);
            _listView.SetEnabled(!_busy.IsBusy);

            _levelsCache.EntriesUpdated.Subscribe(_ => LevelsCacheOnEntriesUpdated()).AddTo(_disposables);

            _levelsExplorerFetchRunner.AddTo(_disposables);
            _loadLevelRunner.AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _passphrase.Dispose();
            _disposables.Dispose();
        }

        public void Tick()
        {
            if (IsVisible)
                _loadingImageView.Tick();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();

            _levelsExplorerFetchRunner.CallAsync();
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _loadingImageView.Hide();
            _levelsExplorerFetchRunner.Cancel();
            _levelsCache.Clear(_gameData.MetaInfo);
        }

        private void SearchTextChanged(ChangeEvent<string> e)
        {
            Debug.Log($"Search text: {e.newValue}");
        }
    }
}