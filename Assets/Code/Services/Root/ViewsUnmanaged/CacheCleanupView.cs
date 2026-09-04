using System.Threading;
using BH.Services.Root.Services;
using BH.Services.Shared.Progress;
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.ViewsUnmanaged
{
    // SETTINGS -> OTHER, four buttons. It sits on the SHARED settings screen rather than in the
    // editor's own, and that is the author's own call restated: what these sweep is device storage,
    // not a level being edited, so a player who never opens the editor can still reclaim it.
    //
    // EVERY BUTTON ASKS FIRST, the two orphan sweeps included. Deleting is irreversible either way,
    // and a scan of the level sources can miss a folder that is merely not mounted yet - so the
    // confirmation names the exact number the plan resolved, which is also the only honest way to
    // say "nothing to clean" before anything is deleted.
    //
    // THE PLAN IS TAKEN BEFORE THE QUESTION AND CARRIED OUT AFTER IT. Counting again on confirm
    // would be counting a different moment, and the number the player agreed to would not be the
    // number that went.

    /// <summary> The storage-cleanup rows on the Settings screen's Other tab. </summary>
    public class CacheCleanupView : View
    {
        private const string TitleKey = "settings_other_cache-title";
        private const string ResultKey = "settings_other_cache-result";
        private const string NothingKey = "settings_other_cache-nothing";
        private const string RefusedKey = "settings_other_cache-refused";
        private const string CleanKey = "settings_other_cache-clean";
        private const string DeleteKey = "settings_other_cache-delete";

        private const string OrphanStatisticsKey = "settings_other_cache-orphan-statistics";
        private const string OrphanBackupsKey = "settings_other_cache-orphan-backups";
        private const string AllStatisticsKey = "settings_other_cache-all-statistics";
        private const string AllBackupsKey = "settings_other_cache-all-backups";

        private const string ConfirmOrphanStatisticsKey = "settings_other_cache-confirm-orphan-statistics";
        private const string ConfirmOrphanBackupsKey = "settings_other_cache-confirm-orphan-backups";
        private const string ConfirmAllStatisticsKey = "settings_other_cache-confirm-all-statistics";
        private const string ConfirmAllBackupsKey = "settings_other_cache-confirm-all-backups";

        private readonly ILocalizedText _text;
        private readonly LevelCacheCleanupService _cleanup;
        private readonly DangerousActionView _dangerousAction;

        private readonly Label _title;
        private readonly Label _orphanStatisticsLabel;
        private readonly Label _orphanBackupsLabel;
        private readonly Label _allStatisticsLabel;
        private readonly Label _allBackupsLabel;
        private readonly Label _result;

        private readonly Button _orphanStatistics;
        private readonly Button _orphanBackups;
        private readonly Button _allStatistics;
        private readonly Button _allBackups;

        private readonly BusyButtonView _orphanStatisticsBusy;
        private readonly BusyButtonView _orphanBackupsBusy;
        private readonly BusyButtonView _allStatisticsBusy;
        private readonly BusyButtonView _allBackupsBusy;

        // TWO RUNNERS, because the operation is two: resolving what a cleanup covers, and then
        // carrying out the plan the player agreed to. One runner cannot hold both, and folding
        // them together would mean re-planning after the confirmation - a different moment, and a
        // different number from the one that was agreed to.
        private readonly AsyncRunner<CacheCleanupKind> _planRunner;
        private readonly AsyncRunner<CacheCleanupPlan> _applyRunner;
        private readonly CompositeDisposable _disposables = new(10);

        public CacheCleanupView(ILocalizedText text, LevelCacheCleanupService cleanup,
            DangerousActionView dangerousAction, BusyGateService busy, VisualElement root) : base(root)
        {
            _text = text;
            _cleanup = cleanup;
            _dangerousAction = dangerousAction;

            _title = Root.Q<Label>("cache-cleanup-title");
            _orphanStatisticsLabel = Root.Q<Label>("cache-orphan-statistics-label");
            _orphanBackupsLabel = Root.Q<Label>("cache-orphan-backups-label");
            _allStatisticsLabel = Root.Q<Label>("cache-all-statistics-label");
            _allBackupsLabel = Root.Q<Label>("cache-all-backups-label");
            _result = Root.Q<Label>("cache-cleanup-result");

            _orphanStatistics = Root.Q<Button>("cache-clear-orphan-statistics");
            _orphanBackups = Root.Q<Button>("cache-clear-orphan-backups");
            _allStatistics = Root.Q<Button>("cache-clear-all-statistics");
            _allBackups = Root.Q<Button>("cache-clear-all-backups");

            // Availability goes THROUGH the wrapper and never as a SetEnabled beside it: two writers
            // over one button is the bug BusyButtonView's own header records.
            _orphanStatisticsBusy = new BusyButtonView(busy, _orphanStatistics);
            _orphanBackupsBusy = new BusyButtonView(busy, _orphanBackups);
            _allStatisticsBusy = new BusyButtonView(busy, _allStatistics);
            _allBackupsBusy = new BusyButtonView(busy, _allBackups);

            _planRunner = new AsyncRunner<CacheCleanupKind>(Plan);
            _applyRunner = new AsyncRunner<CacheCleanupPlan>(Apply);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            RefreshLabels();

            _orphanStatistics.SubscribeCallback<ClickEvent>(
                _ => _planRunner.CallAsync(CacheCleanupKind.OrphanStatistics)).AddTo(_disposables);
            _orphanBackups.SubscribeCallback<ClickEvent>(
                _ => _planRunner.CallAsync(CacheCleanupKind.OrphanBackups)).AddTo(_disposables);
            _allStatistics.SubscribeCallback<ClickEvent>(
                _ => _planRunner.CallAsync(CacheCleanupKind.AllStatistics)).AddTo(_disposables);
            _allBackups.SubscribeCallback<ClickEvent>(
                _ => _planRunner.CallAsync(CacheCleanupKind.AllBackups)).AddTo(_disposables);

            _orphanStatisticsBusy.Register().AddTo(_disposables);
            _orphanBackupsBusy.Register().AddTo(_disposables);
            _allStatisticsBusy.Register().AddTo(_disposables);
            _allBackupsBusy.Register().AddTo(_disposables);

            _text.LanguageChanged.Subscribe(_ => RefreshLabels()).AddTo(_disposables);
            _planRunner.AddTo(_disposables);
            _applyRunner.AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();

            // A result line from the last visit says nothing about this one, and a stale count is
            // worse than none - it reads as something having just happened.
            _result.text = string.Empty;
        }

        private void RefreshLabels()
        {
            _title.text = _text.Get(TitleKey);
            _orphanStatisticsLabel.text = _text.Get(OrphanStatisticsKey);
            _orphanBackupsLabel.text = _text.Get(OrphanBackupsKey);
            _allStatisticsLabel.text = _text.Get(AllStatisticsKey);
            _allBackupsLabel.text = _text.Get(AllBackupsKey);

            _orphanStatistics.text = _text.Get(CleanKey);
            _orphanBackups.text = _text.Get(CleanKey);
            _allStatistics.text = _text.Get(DeleteKey);
            _allBackups.text = _text.Get(DeleteKey);
        }

        // AsyncRunner is not a gate - its CallAsync cancels the run in flight and starts another -
        // so the busy slot is checked in front of it, exactly as every other write button here does.
        private async UniTask Plan(CacheCleanupKind kind, CancellationToken token)
        {
            var plan = await _cleanup.PlanAsync(kind, token);

            if (plan.Refused)
            {
                _result.text = _text.Get(RefusedKey);
                return;
            }

            if (plan.Count == 0)
            {
                _result.text = _text.Get(NothingKey);
                return;
            }

            // string.Format rather than the table's own substitution: an entry created by a CSV
            // import carries IsSmart = false, so its {0} would reach the screen as literal braces.
            var message = string.Format(_text.Get(ConfirmKeyOf(kind)), plan.Count);
            _dangerousAction.Open(message, () => _applyRunner.CallAsync(plan));
        }

        // The confirmed half. The plan is already resolved, so all that is left is the deletion -
        // and the busy slot ApplyAsync takes is what stops a second confirmation from doubling it.
        private async UniTask Apply(CacheCleanupPlan plan, CancellationToken token)
        {
            var deleted = await _cleanup.ApplyAsync(plan);
            _result.text = string.Format(_text.Get(ResultKey), deleted);
        }

        private static string ConfirmKeyOf(CacheCleanupKind kind) => kind switch
        {
            CacheCleanupKind.OrphanStatistics => ConfirmOrphanStatisticsKey,
            CacheCleanupKind.OrphanBackups => ConfirmOrphanBackupsKey,
            CacheCleanupKind.AllStatistics => ConfirmAllStatisticsKey,
            _ => ConfirmAllBackupsKey,
        };
    }
}
