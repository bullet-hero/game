using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Models;
using BH.Core.Models.Levels;
using BH.Core.Services;
using BH.SDK.Models.Primitives;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared.Performance;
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
    // What is left after the browser became shared: Back, the passphrase prompt, the spinner and "choosing
    // a level opens its detail screen". Browsing itself is LevelBrowserView, also instanced by the editor.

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
            LocalizationService localization, ILocalizedText text,
            StatisticsService statistics, ContextMenuView contextMenu, LevelDeleteView levelDelete,
            LevelDeleteService levelDeleteService, IFieldInputOpener fieldInput,
            LaunchArgsService launchArgs, UpdateRequiredView updateRequired,
            LevelBrowserStates browserStates, LevelFiltersView filters, DeviceProfileService deviceProfiles,
            VisualElement root)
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
                contextMenu, browserStates.Get(LevelBrowserHost.Menu), filters,
                selection.LongPressDelay, selection.LongPressMoveThreshold);

            // THE MENU HANDS THE BROWSER ITS PROGRESS AND THE EDITOR DOES NOT. Same view, same
            // markup; the editor lists levels to open them for editing, where a percentage is noise
            // and reading a file per row is cost for nothing.
            _browser.SetProgressSource(_statistics);
            _browser.SetPerformanceSource(meta => deviceProfiles.BandOf(meta, gameData.Settings));

            // Back shares the search row: authored here because the editor's copy has none, and moved into
            // the browser's leading slot, the only place two .uxml files can meet on one line.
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

            // REMOVABILITY IS THE WHOLE RULE HERE, unlike in the editor, which additionally refuses
            // the level it currently has open. A shipped level has no folder to remove; a workshop
            // one is removed by unsubscribing first (LevelDeleteService).
            _browser.SetDeletePolicy(_levelsExplorer.IsRemovable);
            _browser.DeleteRequested.Subscribe(info => _deleteLevelRunner.CallAsync(info))
                .AddTo(_disposables);

            _levelsCache.EntriesUpdated.Subscribe(_ => OnEntriesUpdated()).AddTo(_disposables);

            // The whole list, but once per frame: the prefetch announces every level it read, and the
            // browser folds a burst of these into one rebuild (LevelBrowserView.Refresh).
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

            _browser.ApplyDefaultLayout(_gameData.Settings.Interface.LevelsLayout);
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Close);
            _levelsExplorerFetchRunner.CallAsync();

            // A fetch over levels the cache already lists raises no update, so the target is asked now too.
            TryOpenLaunchTarget();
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

        // Asked on every scan update: scanning yields levels one at a time and `--level` may arrive last.
        // The service takes the request only on a match, otherwise the player is left in the browser.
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

        // The cache is dropped first: Fetch only ADDS, so a vanished folder would stay listed. Uses
        // Clear(MetaInfo), not Clear(), so the held level keeps its loaded meta (no disposed texture).
        private void Rescan()
        {
            _levelsCache.Clear(_gameData.MetaInfo);
            _levelsExplorerFetchRunner.CallAsync();
        }

        // Asked here, before the scope switch: the passphrase is cached by the time the game scope loads,
        // and a declined prompt leaves the browser as it was.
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

        // No passphrase on purpose: reading a level is not what decides whether its owner may delete it,
        // and a protected level nobody has the password to could otherwise never be removed.
        private async UniTask DeleteLevel(LevelMetaInfo info, CancellationToken token)
        {
            if (!info.IsValid()) return;

            var name = info.NewerFile ? info.LevelDirectory.Name : _localization.Resolve(info.Meta.LevelName);
            var answer = await _levelDelete.AskAsync(name, token, !_levelsExplorer.IsWritable(info));
            if (!answer.Confirmed) return;

            await _levelDeleteService.DeleteAsync(info, answer.DeleteStatistics,
                answer.DeleteBackups, token);
        }

        private void Close() => Manager.Back();
        private void Close(ClickEvent e) => Manager.Back();
    }
}