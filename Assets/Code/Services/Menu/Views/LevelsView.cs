using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BH.Core.Services;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Meta;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Menu.Views
{
    public class LevelsView : View, ITickable
    {
        private readonly GameData _gameData;
        private readonly LocalizationService _localization;
        private readonly MenuSettings _menuSettings;
        private readonly KeybindingsService _keybindings;
        private readonly LevelsCache _levelsCache;
        private readonly LevelProtectionService _protection;
        private readonly LevelPassphraseView _passphrase;
        
        private readonly AsyncRunner _levelsExplorerFetchRunner;
        private readonly AsyncRunner<LevelMetaInfo> _loadLevelRunner;

        private readonly Button _back;
        private readonly TextField _search;
        private readonly LoadingImageView _loadingImageView;
        private readonly ListView _listView;

        private readonly CompositeDisposable _disposables;
        
        public LevelsView(GameData gameData, MenuSettings menuSettings, KeybindingsService keybindings,
            LevelsExplorer levelsExplorer, LevelsCache levelsCache, LevelProtectionService protection,
            LocalizationService localization, VisualElement root) : base(root)
        {
            _localization = localization;
            _protection = protection;
            _passphrase = new LevelPassphraseView(root.Q<VisualElement>("level-passphrase"));
            _gameData = gameData;
            _menuSettings = menuSettings;
            _keybindings = keybindings;
            _levelsCache = levelsCache;
            
            _levelsExplorerFetchRunner = new AsyncRunner(levelsExplorer.Fetch);
            _loadLevelRunner = new AsyncRunner<LevelMetaInfo>(LoadLevel);

            _back = Root.Q<Button>("back");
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
        
        private VisualElement MakeItem() => _menuSettings.LevelPreviewTemplate.Instantiate();
        private void BindItem(VisualElement element, int index)
        {
            var logo = element.Q<Image>("logo");
            var label = element.Q<Label>("label");
            var description = element.Q<Label>("description");
            var ageRating = element.Q<Label>("age-rating");

            var info = _levelsCache.List[index];
            logo.image = info.Logo;
            label.text = _localization.Resolve(info.Meta.LevelName);
            description.text = _localization.Resolve(info.Meta.LevelDescription);

            // A glyph rather than a word: metadata is never encrypted, so the card is complete
            // either way, and this only says which of them will ask for something.
            element.Q<Label>("lock").text = info.LevelProtected ? LockGlyph : string.Empty;

            // A row shows the rating straight off LevelMeta, which the browser already has in
            // memory. Nothing here opens level.json - that is hundreds of files for one badge each.
            var rating = info.Meta.LevelAgeRating;
            ageRating.text = rating == AgeRating.Unrated
                ? string.Empty
                : LicensingDisplayUtils.GetAgeRatingLabel(rating);
        }
        private void ListViewOnItemsChosen(IEnumerable<object> selectedItems)
        {
            var item = selectedItems.FirstOrDefault(obj => obj is LevelMetaInfo info && info.IsValid());
            if (item == null) return;
            
            var info = (LevelMetaInfo)item;
            _loadLevelRunner.CallAsync(info);
        }
        private const string LockGlyph = "🔒";

        // ASKED HERE, BEFORE THE SCOPE SWITCH, which is the whole point of prompting from the
        // browser: by the time the game scope starts loading, the passphrase is already cached and
        // nothing downstream has to know the level was protected. A declined prompt leaves the
        // browser exactly as it was.
        private async UniTask LoadLevel(LevelMetaInfo info, CancellationToken token)
        {
            if (info.LevelProtected && !_protection.Has(info.Meta.LevelId))
            {
                var name = _localization.Resolve(info.Meta.LevelName);
                var typed = await _passphrase.AskAsync(name, string.Empty, token);
                if (typed == null) return;

                _protection.Set(info.Meta.LevelId, typed);
            }

            _gameData.SetMeta(info);
            Manager.Show<LevelView>();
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
            _back.SubscribeCallback<ClickEvent>(Close).AddTo(_disposables);
            _search.SubscribeCallbackValue(SearchTextChanged).AddTo(_disposables);
            _levelsCache.EntriesUpdated.Subscribe(_ => LevelsCacheOnEntriesUpdated()).AddTo(_disposables);
            
            _levelsExplorerFetchRunner.AddTo(_disposables);
            _loadLevelRunner.AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        public void Tick()
        {
            if (IsVisible) 
                _loadingImageView.Tick();
        }
        
        private IDisposable _cancelDisposable;
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancel(Close);
            _levelsExplorerFetchRunner.CallAsync();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _levelsExplorerFetchRunner.Cancel();
            
            _loadingImageView.Hide();
            _levelsCache.Clear(_gameData.MetaInfo);
        }
        
        private void Close()
        {
            Manager.Back();
        }
        private void Close(ClickEvent e)
        {
            Manager.Back();
        }
        private void SearchTextChanged(ChangeEvent<string> e)
        {
            Debug.Log($"Search text: {e.newValue}");
        }
    }
}