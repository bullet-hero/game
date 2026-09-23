using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Models;
using BH.Core.Models.Levels;
using BH.Core.Services;
using BH.SDK.Models.Primitives;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Levels;
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Menu.Views
{
    // WHAT IS LEFT OF THIS SCREEN after the browser became shared: Back, the passphrase prompt, the
    // loading spinner, and the one line that says what choosing a level means here - open its
    // detail screen. Everything that is browsing - the field, the ranking, the source chips, the
    // grid/list toggle and the cells - is LevelBrowserView, instanced identically by the editor's
    // Open Level panel.
    //
    // The two screens were near-identical copies before, down to both having a `search` field whose
    // handler was a Debug.Log. Neither had ever filtered anything.

    public class LevelsView : View, ITickable
    {
        private readonly GameData _gameData;
        private readonly LocalizationService _localization;
        private readonly KeybindingsService _keybindings;
        private readonly LevelsCache _levelsCache;
        private readonly LevelProtectionService _protection;

        private readonly LevelPassphraseView _passphrase;

        // Taken from the explorer rather than injected: the same type resolves to an EMPTY list in a
        // child scope - see LevelsExplorer.Sources for why - and a filter row built from that list
        // simply never appeared.
        private readonly LevelsExplorer _levelsExplorer;

        private readonly AsyncRunner _levelsExplorerFetchRunner;
        private readonly AsyncRunner<LevelMetaInfo> _loadLevelRunner;

        private readonly Button _back;
        private readonly LoadingImageView _loadingImageView;
        private readonly LevelBrowserView _browser;
        private readonly OrientationService _orientation;

        private readonly StatisticsService _statistics;
        private readonly LaunchArgsService _launchArgs;
        private readonly List<LevelId> _prefetchIds = new();

        // The delete pair: the window that asks, and the service that carries it out. Both are
        // app-wide, so the editor's browser deletes a level through exactly the same two.
        private readonly LevelDeleteView _levelDelete;
        private readonly UpdateRequiredView _updateRequired;
        private readonly LevelDeleteService _levelDeleteService;
        private readonly AsyncRunner<LevelMetaInfo> _deleteLevelRunner;

        private readonly CompositeDisposable _disposables;

        public LevelsView(GameData gameData, KeybindingsService keybindings,
            LevelsExplorer levelsExplorer, LevelsCache levelsCache, LevelProtectionService protection,
            LocalizationService localization, ILocalizedText text, OrientationService orientation,
            StatisticsService statistics, ContextMenuView contextMenu, LevelDeleteView levelDelete,
            LevelDeleteService levelDeleteService, IFieldInputOpener fieldInput,
            LaunchArgsService launchArgs, UpdateRequiredView updateRequired, VisualElement root)
            : base(root)
        {
            _updateRequired = updateRequired;
            _statistics = statistics;
            _launchArgs = launchArgs;
            _levelDelete = levelDelete;
            _levelDeleteService = levelDeleteService;
            _deleteLevelRunner = new AsyncRunner<LevelMetaInfo>(DeleteLevel);
            _localization = localization;
            _protection = protection;
            _passphrase = new LevelPassphraseView(root.Q<VisualElement>("level-passphrase"), fieldInput, keybindings);
            _gameData = gameData;
            _keybindings = keybindings;
            _levelsCache = levelsCache;
            _orientation = orientation;
            _levelsExplorer = levelsExplorer;

            _levelsExplorerFetchRunner = new AsyncRunner(levelsExplorer.Fetch);
            _loadLevelRunner = new AsyncRunner<LevelMetaInfo>(LoadLevel);

            _back = Root.Q<Button>("back");
            _loadingImageView = new LoadingImageView(root.Q("loading-image"));
            // The hold's two numbers come from the GameEditor group, which is where they were first
            // authored and where the author can already find them - one gesture, one tuning, rather
            // than a second pair that has to be kept in step with it.
            var selection = gameData.Settings.GameEditor.Selection;
            _browser = new LevelBrowserView(root.Q("level-browser"), text, localization,
                contextMenu, selection.LongPressDelay, selection.LongPressMoveThreshold);

            // THE MENU HANDS THE BROWSER ITS PROGRESS AND THE EDITOR DOES NOT. Same view, same
            // markup; the editor lists levels to open them for editing, where a percentage is noise
            // and reading a file per row is cost for nothing.
            _browser.SetProgressSource(_statistics);

            // BACK SHARES THE SEARCH ROW. It is authored in this screen's own markup, because it
            // belongs to the screen rather than to the browser - the editor's copy has no Back at
            // all - and it is moved into the browser's leading slot here, since that is the only
            // place two elements from two different .uxml files can end up on one line.
            _browser.LeadingSlot?.Add(_back);

            _disposables = new CompositeDisposable(6);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _back.SubscribeCallback<ClickEvent>(Close).AddTo(_disposables);

            var sources = _levelsExplorer.Sources;
            var ids = new List<string>(sources.Count);
            foreach (var source in sources) ids.Add(source.Id);
            _browser.Register(ids).AddTo(_disposables);

            _browser.RefreshRequested += RefreshBrowser;
            _browser.RescanRequested += Rescan;
            _browser.Chosen.Subscribe(info => _loadLevelRunner.CallAsync(info)).AddTo(_disposables);

            // WRITABILITY IS THE WHOLE RULE HERE, unlike in the editor, which additionally refuses
            // the level it currently has open. A shipped level has no folder to remove and a
            // workshop one may not be touched; both come back false from the one shared resolver.
            _browser.SetDeletePolicy(_levelsExplorer.IsWritable);
            _browser.DeleteRequested.Subscribe(info => _deleteLevelRunner.CallAsync(info))
                .AddTo(_disposables);

            // A resize across the breakpoint changes which layout reads better, and the browser only
            // uses this to pick a DEFAULT - a player who toggled it keeps their choice until the next
            // time the frame's shape changes.
            _orientation.PortraitChanged.Subscribe(_browser.SetPortrait).AddTo(_disposables);

            _levelsCache.EntriesUpdated.Subscribe(_ => OnEntriesUpdated()).AddTo(_disposables);

            // One row rather than the whole list: a run that just ended changes exactly one level,
            // and rebuilding hundreds of cells for it would be visible on a phone.
            _statistics.BadgeUpdated.Subscribe(_ => RefreshBrowser()).AddTo(_disposables);

            _levelsExplorerFetchRunner.AddTo(_disposables);
            _loadLevelRunner.AddTo(_disposables);
            _deleteLevelRunner.AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();

            _browser.RefreshRequested -= RefreshBrowser;
            _browser.RescanRequested -= Rescan;
            _browser.Dispose();
            _disposables.Dispose();
        }

        public void Tick()
        {
            if (IsVisible) _loadingImageView.Tick();
        }

        private IDisposable _cancelDisposable;

        protected override void ShowImpl()
        {
            base.ShowImpl();

            _cancelDisposable = _keybindings.SubscribeCancelWindow(Close);
            _browser.SetPortrait(_orientation.IsPortrait);
            _levelsExplorerFetchRunner.CallAsync();
        }

        protected override void HideImpl()
        {
            base.HideImpl();

            _cancelDisposable?.Dispose();
            _levelsExplorerFetchRunner.Cancel();

            // The card menu lives in the panel's overlay-host and would otherwise stay open over
            // whichever screen comes next.
            _browser.CloseMenu();

            _loadingImageView.Hide();
            _levelsCache.Clear(_gameData.MetaInfo);
        }

        // The spinner covers "nothing has arrived yet", never "nothing matched" - the browser's own
        // empty line is what says the second, and showing both at once would read as a stuck scan.
        private void OnEntriesUpdated()
        {
            if (_levelsCache.List.Count == 0) _loadingImageView.Show();
            else _loadingImageView.Hide();

            PrefetchProgress();
            RefreshBrowser();
            TryOpenLaunchTarget();
        }

        // ASKED ON EVERY SCAN UPDATE, because a scan produces its levels one at a time and the one
        // `--level` named may be the last to arrive. The service takes the request only on a match,
        // so a target nothing answers for leaves the player standing in the browser with the search
        // field already in front of them - which is the only useful place to be left.
        private void TryOpenLaunchTarget()
        {
            if (!IsVisible) return;
            if (!_launchArgs.TryTakeLevel(_levelsCache.List, out var info)) return;

            _loadLevelRunner.CallAsync(info);
        }

        // Reads the statistics of whatever the scan has found so far. Cheap by construction: a level
        // that has never been played has no file, and the store answers that with one existence
        // probe rather than by opening anything.
        private void PrefetchProgress()
        {
            if (_levelsCache.List.Count == 0) return;

            _prefetchIds.Clear();
            foreach (var info in _levelsCache.List)
                if (info.Meta != null)
                    _prefetchIds.Add(info.Meta.LevelId);

            _statistics.PrefetchAsync(_prefetchIds).Forget();
        }

        private void RefreshBrowser()
            => _browser.Refresh(_levelsCache.List, _levelsCache.SourceOf, _levelsCache.ConfidenceOf);

        // THE CACHE IS DROPPED FIRST, and that is the whole difference between this and the fetch
        // ShowImpl runs. LevelsExplorer.Fetch only ADDS - a level whose folder is gone stays listed
        // forever otherwise - so a scan meant to answer "what is actually there now" starts from
        // nothing. It is `Clear(MetaInfo)` rather than `Clear()` for the reason HideImpl already
        // uses that overload: the level the game currently holds keeps its loaded meta, so nothing
        // on screen is left pointing at a texture this call disposed. With no valid meta the
        // overload IS Clear().
        private void Rescan()
        {
            _levelsCache.Clear(_gameData.MetaInfo);
            _levelsExplorerFetchRunner.CallAsync();
        }

        // ASKED HERE, BEFORE THE SCOPE SWITCH, which is the whole point of prompting from the
        // browser: by the time the game scope starts loading, the passphrase is already cached and
        // nothing downstream has to know the level was protected. A declined prompt leaves the
        // browser exactly as it was.
        private async UniTask LoadLevel(LevelMetaInfo info, CancellationToken token)
        {
            if (!info.IsValid()) return;

            // There is nothing to show about a newer level and nothing to do with it but update.
            if (info.NewerThanThisBuild)
            {
                _updateRequired.Open(UpdateRequiredReason.Level);
                return;
            }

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

        // NO PASSPHRASE IS ASKED FOR, and that is deliberate rather than an omission: deleting a
        // level removes the folder, and being able to read what is inside it is not what decides
        // whether its owner may throw it away. Asking would also mean a protected level nobody has
        // the password to could never be removed at all.
        private async UniTask DeleteLevel(LevelMetaInfo info, CancellationToken token)
        {
            if (!info.IsValid()) return;

            var name = info.NewerFile ? info.LevelDirectory.Name : _localization.Resolve(info.Meta.LevelName);
            var answer = await _levelDelete.AskAsync(name, token);
            if (!answer.Confirmed) return;

            await _levelDeleteService.DeleteAsync(info, answer.DeleteStatistics,
                answer.DeleteBackups, token);
        }

        private void Close() => Manager.Back();
        private void Close(ClickEvent e) => Manager.Back();
    }
}