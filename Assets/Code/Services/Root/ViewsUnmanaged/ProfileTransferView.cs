using BH.SDK.Models.Profile;
using System.Threading;
using BH.SDK.Services.Profile;
using BH.Services.Root.Services.ProfileTransfer;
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
    // SETTINGS -> OTHER, beside the storage cleanup and for the same reason: what this moves is the
    // device's own data, not a level being edited. The section hides itself where there is no picker
    // to move it through (iOS, WebGL) rather than offering buttons that cannot work.
    //
    // IMPORT AND RESTORE ARE MAIN-MENU ONLY (ProfileTransferService's header says why); Settings is
    // also reachable from a paused run and from the editor, so there the two buttons stay visible,
    // disabled, with the reason under them - the same choice QuickSetupView makes for the tutorial.
    //
    // A MERGE ASKS TWICE, decided with the author: the transfer window chooses it, and once the merge
    // is planned a second window names exactly what it will replace before anything is written.

    /// <summary> The profile transfer rows on the Settings screen's Other tab: export, import, and the
    /// one backup an import keeps. </summary>
    public class ProfileTransferView : View
    {
        private const string TitleKey = "settings_profile-transfer_title";
        private const string ExportKey = "settings_profile-transfer_export";
        private const string ImportKey = "settings_profile-transfer_import";
        private const string MenuOnlyKey = "settings_profile-transfer_menu-only";
        private const string BackupTitleKey = "settings_profile-transfer_backup-title";
        private const string BackupNoneKey = "settings_profile-transfer_backup-none";
        private const string BackupInfoKey = "settings_profile-transfer_backup-info";
        private const string RestoreKey = "settings_profile-transfer_backup-restore";
        private const string SaveAsKey = "settings_profile-transfer_backup-save-as";
        private const string DeleteKey = "settings_profile-transfer_backup-delete";
        private const string ConfirmRestoreKey = "settings_profile-transfer_confirm-restore";
        private const string ConfirmDeleteKey = "settings_profile-transfer_confirm-delete-backup";
        private const string ConfirmMergeKey = "settings_profile-transfer_confirm-merge";
        private const string ConfirmReplaceKey = "settings_profile-transfer_confirm-replace";
        private const string CategoryLevelsKey = "settings_profile-transfer_category-levels";
        private const string CategoryStatisticsKey = "settings_profile-transfer_category-statistics";
        private const string CategorySettingsKey = "settings_profile-transfer_category-settings";
        private const string CategoryLibraryKey = "settings_profile-transfer_category-library";
        private const string CategoryBackupsKey = "settings_profile-transfer_category-backups";
        private const string CategoryReportsKey = "settings_profile-transfer_category-reports";
        private const string CategoryRecordingsKey = "settings_profile-transfer_category-recordings";
        private const string ClearCacheKey = "settings_profile-transfer_clear-cache";
        private const string ConfirmClearCacheKey = "settings_profile-transfer_confirm-clear-cache";
        private const string CacheClearedKey = "settings_profile-transfer_result-cache-cleared";

        private const string ExportedKey = "settings_profile-transfer_result-exported";
        private const string ImportedKey = "settings_profile-transfer_result-imported";
        private const string MergedKey = "settings_profile-transfer_result-merged";
        private const string SavedKey = "settings_profile-transfer_result-saved";
        private const string FailedKey = "settings_profile-transfer_failed";
        private const string ExportCancelledKey = "settings_profile-transfer_result-export-cancelled";
        private const string RefusedNewerKey = "settings_profile-transfer_refused-newer";
        private const string RefusedNotZipKey = "settings_profile-transfer_refused-not-zip";
        private const string RefusedNotProfileKey = "settings_profile-transfer_refused-not-profile";
        private const string RefusedEncryptedKey = "settings_profile-transfer_refused-encrypted";
        private const string RefusedDamagedKey = "settings_profile-transfer_refused-damaged";

        private readonly ILocalizedText _text;
        private readonly ProfileTransferService _transfer;
        private readonly ProfileTransferWindowView _window;
        private readonly DangerousActionView _dangerousAction;
        private readonly BusyGateService _busy;

        private readonly Label _title;
        private readonly Label _note;
        private readonly Label _backupTitle;
        private readonly Label _backupInfo;
        private readonly Label _result;
        private readonly Button _export;
        private readonly Button _import;
        private readonly Button _restore;
        private readonly Button _saveAs;
        private readonly Button _delete;
        private readonly Button _clearCache;

        private readonly BusyButtonView _exportBusy;
        private readonly BusyButtonView _importBusy;
        private readonly BusyButtonView _restoreBusy;
        private readonly BusyButtonView _saveAsBusy;
        private readonly BusyButtonView _deleteBusy;
        private readonly BusyButtonView _clearCacheBusy;

        // Measured when the panel is shown or the backup changes, never per availability check: it is a
        // walk of a folder, and the busy wrapper asks on every change of the slot.
        private long _cacheBytes;
        private bool _exporting;

        private readonly AsyncRunner _exportRunner;
        private readonly AsyncRunner _importRunner;
        private readonly AsyncRunner _restoreRunner;
        private readonly AsyncRunner _saveAsRunner;
        private readonly CompositeDisposable _disposables = new(16);

        public ProfileTransferView(ILocalizedText text, ProfileTransferService transfer,
            ProfileTransferWindowView window, DangerousActionView dangerousAction, BusyGateService busy,
            VisualElement root) : base(root)
        {
            _text = text;
            _transfer = transfer;
            _window = window;
            _dangerousAction = dangerousAction;
            _busy = busy;

            _title = Root.Q<Label>("profile-transfer-panel-title");
            _note = Root.Q<Label>("profile-transfer-note");
            _backupTitle = Root.Q<Label>("profile-transfer-backup-title");
            _backupInfo = Root.Q<Label>("profile-transfer-backup-info");
            _result = Root.Q<Label>("profile-transfer-result");
            _export = Root.Q<Button>("profile-transfer-export");
            _import = Root.Q<Button>("profile-transfer-import");
            _restore = Root.Q<Button>("profile-transfer-restore");
            _saveAs = Root.Q<Button>("profile-transfer-save-as");
            _delete = Root.Q<Button>("profile-transfer-delete");
            _clearCache = Root.Q<Button>("profile-transfer-clear-cache");

            // Availability goes THROUGH the wrapper, never as a SetEnabled beside it.
            _exportBusy = new BusyButtonView(busy, _export);
            _importBusy = new BusyButtonView(busy, _import, () => _transfer.CanImportHere);
            _restoreBusy = new BusyButtonView(busy, _restore,
                () => _transfer.CanImportHere && _transfer.BackupInfo.HasValue);
            _saveAsBusy = new BusyButtonView(busy, _saveAs, () => _transfer.BackupInfo.HasValue);
            _deleteBusy = new BusyButtonView(busy, _delete, () => _transfer.BackupInfo.HasValue);
            _clearCacheBusy = new BusyButtonView(busy, _clearCache, () => _cacheBytes > 0);

            _exportRunner = new AsyncRunner(Export);
            _importRunner = new AsyncRunner(Import);
            _restoreRunner = new AsyncRunner(Restore);
            _saveAsRunner = new AsyncRunner(SaveAs);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            Root.style.display = _transfer.IsSupported ? DisplayStyle.Flex : DisplayStyle.None;
            RefreshLabels();

            // AsyncRunner is not a gate - CallAsync cancels the run in flight and starts another - so
            // the busy slot is checked in front of every one of them.
            _export.SubscribeCallback<ClickEvent>(_ => Run(_exportRunner)).AddTo(_disposables);
            _import.SubscribeCallback<ClickEvent>(_ => Run(_importRunner)).AddTo(_disposables);
            _saveAs.SubscribeCallback<ClickEvent>(_ => Run(_saveAsRunner)).AddTo(_disposables);
            _restore.SubscribeCallback<ClickEvent>(_ =>
            {
                var info = _transfer.BackupInfo;
                if (!info.HasValue || _busy.IsBusy) return;
                _dangerousAction.Open(_text.Get(ConfirmRestoreKey, info.Value.CreatedUtc.ToLocalTime().ToString("g")),
                    () => Run(_restoreRunner));
            }).AddTo(_disposables);
            _delete.SubscribeCallback<ClickEvent>(_ =>
            {
                if (!_transfer.BackupInfo.HasValue || _busy.IsBusy) return;
                _dangerousAction.Open(_text.Get(ConfirmDeleteKey), () => _transfer.DeleteBackup());
            }).AddTo(_disposables);
            _clearCache.SubscribeCallback<ClickEvent>(_ =>
            {
                if (_busy.IsBusy) return;

                var bytes = _transfer.CacheBytes;
                if (bytes <= 0) return;

                _dangerousAction.Open(_text.Get(ConfirmClearCacheKey, ProfileTransferWindowView.FormatSize(bytes)),
                    () =>
                    {
                        var freed = _transfer.ClearCache();
                        if (freed >= 0)
                            _result.text = _text.Get(CacheClearedKey, ProfileTransferWindowView.FormatSize(freed));
                    });
            }).AddTo(_disposables);

            _exportBusy.Register().AddTo(_disposables);
            _importBusy.Register().AddTo(_disposables);
            _restoreBusy.Register().AddTo(_disposables);
            _saveAsBusy.Register().AddTo(_disposables);
            _deleteBusy.Register().AddTo(_disposables);
            _clearCacheBusy.Register().AddTo(_disposables);

            _transfer.BackupChanged.Subscribe(_ => RefreshBackup()).AddTo(_disposables);
            _text.LanguageChanged.Subscribe(_ => RefreshLabels()).AddTo(_disposables);
            _exportRunner.AddTo(_disposables);
            _importRunner.AddTo(_disposables);
            _restoreRunner.AddTo(_disposables);
            _saveAsRunner.AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();

            // Which screen Settings was opened over decides the two menu-only buttons, and a result
            // line from the last visit says nothing about this one.
            _result.text = string.Empty;
            RefreshBackup();
        }

        private void Run(AsyncRunner runner)
        {
            if (_busy.IsBusy) return;
            runner.CallAsync();
        }

        private void RefreshLabels()
        {
            _title.text = _text.Get(TitleKey);
            _backupTitle.text = _text.Get(BackupTitleKey);
            _export.text = _text.Get(ExportKey);
            _import.text = _text.Get(ImportKey);
            _restore.text = _text.Get(RestoreKey);
            _saveAs.text = _text.Get(SaveAsKey);
            _delete.text = _text.Get(DeleteKey);
            _clearCache.text = _text.Get(ClearCacheKey);
            RefreshBackup();
        }

        private void RefreshBackup()
        {
            var info = _transfer.BackupInfo;
            _backupInfo.text = info.HasValue
                ? _text.Get(BackupInfoKey, info.Value.CreatedUtc.ToLocalTime().ToString("g"),
                    ProfileTransferWindowView.FormatSize(info.Value.Bytes))
                : _text.Get(BackupNoneKey);

            _note.text = _transfer.CanImportHere ? string.Empty : _text.Get(MenuOnlyKey);
            _note.style.display = _transfer.CanImportHere ? DisplayStyle.None : DisplayStyle.Flex;

            _importBusy.Refresh();
            _restoreBusy.Refresh();
            _saveAsBusy.Refresh();
            _deleteBusy.Refresh();

            _cacheBytes = _transfer.CacheBytes;
            _clearCacheBusy.Refresh();
        }

        private async UniTask Export(CancellationToken token)
        {
            var choice = await _window.AskExportAsync(_transfer.ExportableCategories, token);
            if (choice == null) return;

            _exporting = true;
            try
            {
                Show(await _transfer.ExportAsync(choice.Categories, token));
            }
            finally
            {
                _exporting = false;
            }
        }

        private async UniTask Import(CancellationToken token)
        {
            using var session = await _transfer.PickImportAsync(token);
            if (session == null) return;

            if (session.IsFailed)
            {
                _result.text = _text.Get(FailedKey);
                return;
            }

            if (session.Peek.Result != ProfileReadResult.Ok)
            {
                _result.text = RefusalText(session.Peek.Result, session.Peek.Manifest?.GameVersion);
                return;
            }

            var choice = await _window.AskImportAsync(session.Peek, _transfer.ImportableCategories(session.Peek), token);
            if (choice == null) return;

            Show(await _transfer.ImportAsync(session, choice, summary => Confirm(choice, summary), token));
        }

        // THE QUESTION NAMES WHAT IS ABOUT TO BE OVERWRITTEN: for a merge the counts it planned, for a
        // replace the parts it empties - the same words the transfer window ticked them under.
        private UniTask<bool> Confirm(ProfileTransferChoice choice, ProfileMergeSummary summary)
        {
            if (choice.Mode == ProfileImportMode.Merge)
                return _dangerousAction.AskAsync(_text.Get(ConfirmMergeKey, summary.LevelsAdded,
                    summary.LevelsReplaced, summary.LevelsKept, summary.FilesAdded, summary.FilesKept));

            var names = new System.Collections.Generic.List<string>();
            foreach (var (category, key) in CategoryKeys)
                if ((choice.Categories & category) != 0)
                    names.Add(_text.Get(key));

            return _dangerousAction.AskAsync(_text.Get(ConfirmReplaceKey, string.Join(", ", names)));
        }

        private static readonly (ProfileCategory Category, string Key)[] CategoryKeys =
        {
            (ProfileCategory.Levels, CategoryLevelsKey),
            (ProfileCategory.Statistics, CategoryStatisticsKey),
            (ProfileCategory.Settings, CategorySettingsKey),
            (ProfileCategory.Library, CategoryLibraryKey),
            (ProfileCategory.Backups, CategoryBackupsKey),
            (ProfileCategory.Reports, CategoryReportsKey),
            (ProfileCategory.Recordings, CategoryRecordingsKey),
        };

        private async UniTask Restore(CancellationToken token) => Show(await _transfer.RestoreBackupAsync(token));

        private async UniTask SaveAs(CancellationToken token)
        {
            var outcome = await _transfer.SaveBackupAsAsync(token);
            if (outcome.Result == ProfileTransferResult.Done) _result.text = _text.Get(SavedKey);
            else Show(outcome);
        }

        private void Show(ProfileTransferOutcome outcome)
        {
            RefreshBackup();

            switch (outcome.Result)
            {
                case ProfileTransferResult.Done when outcome.Bytes > 0:
                    _result.text = _text.Get(ExportedKey, outcome.Files,
                        ProfileTransferWindowView.FormatSize(outcome.Bytes));
                    break;
                case ProfileTransferResult.Done when outcome.Summary != null:
                    _result.text = _text.Get(MergedKey, outcome.Summary.LevelsAdded, outcome.Summary.LevelsReplaced,
                        outcome.Summary.LevelsKept);
                    break;
                case ProfileTransferResult.Done:
                    _result.text = _text.Get(ImportedKey);
                    break;
                case ProfileTransferResult.Refused:
                    _result.text = RefusalText(outcome.Refusal, outcome.GameVersion);
                    break;
                case ProfileTransferResult.Failed:
                    _result.text = _text.Get(FailedKey);
                    break;
                case ProfileTransferResult.Cancelled when _exporting:
                    _result.text = _text.Get(ExportCancelledKey);
                    break;
                default:
                    _result.text = string.Empty;
                    break;
            }
        }

        private string RefusalText(ProfileReadResult refusal, string gameVersion) => refusal switch
        {
            ProfileReadResult.NewerGeneration => _text.Get(RefusedNewerKey, gameVersion ?? "?"),
            ProfileReadResult.NotAZip => _text.Get(RefusedNotZipKey),
            ProfileReadResult.NotAProfile => _text.Get(RefusedNotProfileKey),
            ProfileReadResult.Encrypted => _text.Get(RefusedEncryptedKey),
            _ => _text.Get(RefusedDamagedKey),
        };
    }
}
