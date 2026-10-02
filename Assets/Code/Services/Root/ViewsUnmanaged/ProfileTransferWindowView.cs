using System;
using System.Collections.Generic;
using System.Threading;
using BH.SDK.Models.Profile;
using BH.SDK.Services.Profile;
using BH.Services.Root.Services.ProfileTransfer;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    // ONE WINDOW FOR BOTH DIRECTIONS, the LevelDeleteView shape: AskAsync, an answer assembled before
    // Hide resets the controls, Cancel for everything that is not Confirm. Export shows the six
    // categories; import adds the Replace/Merge choice, the warning that goes with each, and the option
    // to keep a copy of the automatic backup outside the game.
    //
    // THE DEFAULTS ARE RESET ON EVERY OPEN, never remembered: autosaves and error reports start off
    // (decided with the author - large, and rarely what a player means by "my profile"), everything
    // else on. A category the archive does not carry, or that the game may not write right now, is
    // unticked and disabled rather than hidden, so the list reads the same every time.

    /// <summary> Asks which categories an export or an import takes, and how an import applies them. </summary>
    public class ProfileTransferWindowView : View, IInitializable
    {
        private const string ExportTitleKey = "settings_profile-transfer_export-title";
        private const string ImportTitleKey = "settings_profile-transfer_import-title";
        private const string ExportMessageKey = "settings_profile-transfer_export-message";
        private const string ImportMessageKey = "settings_profile-transfer_import-message";
        private const string ModeReplaceKey = "settings_profile-transfer_mode-replace";
        private const string ModeMergeKey = "settings_profile-transfer_mode-merge";
        private const string WarningReplaceKey = "settings_profile-transfer_warning-replace";
        private const string WarningMergeKey = "settings_profile-transfer_warning-merge";
        private const string BackupToFolderKey = "settings_profile-transfer_backup-to-folder";
        private const string ConfirmExportKey = "settings_profile-transfer_export";
        private const string ConfirmImportKey = "settings_profile-transfer_import";
        private const string CancelKey = "settings_profile-transfer_cancel";
        private const string LevelsKey = "settings_profile-transfer_category-levels";
        private const string StatisticsKey = "settings_profile-transfer_category-statistics";
        private const string SettingsKey = "settings_profile-transfer_category-settings";
        private const string LibraryKey = "settings_profile-transfer_category-library";
        private const string BackupsKey = "settings_profile-transfer_category-backups";
        private const string ReportsKey = "settings_profile-transfer_category-reports";
        private const string RecordingsKey = "settings_profile-transfer_category-recordings";

        private const ProfileCategory OffByDefault =
            ProfileCategory.Backups | ProfileCategory.Reports | ProfileCategory.Recordings;

        private static readonly ProfileCategory[] Categories =
        {
            ProfileCategory.Levels, ProfileCategory.Statistics, ProfileCategory.Settings,
            ProfileCategory.Library, ProfileCategory.Backups, ProfileCategory.Reports, ProfileCategory.Recordings,
        };

        private readonly ILocalizedText _text;
        private readonly KeybindingsService _keybindings;

        private readonly Label _title;
        private readonly Label _message;
        private readonly Dictionary<ProfileCategory, Toggle> _toggles = new();
        private readonly VisualElement _importOptions;
        private readonly DropdownField _mode;
        private readonly Label _warning;
        private readonly Toggle _backupToFolder;
        private readonly Button _confirm;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(8);

        private UniTaskCompletionSource<ProfileTransferChoice> _pending;
        private IDisposable _cancelDisposable;
        private bool _importing;

        public ProfileTransferWindowView(ILocalizedText text, KeybindingsService keybindings, VisualElement root)
            : base(root)
        {
            _text = text;
            _keybindings = keybindings;

            _title = Root.Q<Label>("profile-transfer-title");
            _message = Root.Q<Label>("profile-transfer-message");
            foreach (var category in Categories)
                _toggles[category] = Root.Q<Toggle>("profile-transfer-" + NameOf(category));

            _importOptions = Root.Q<VisualElement>("profile-transfer-import-options");
            _mode = Root.Q<DropdownField>("profile-transfer-mode");
            _warning = Root.Q<Label>("profile-transfer-warning");
            _backupToFolder = Root.Q<Toggle>("profile-transfer-backup-to-folder");
            _confirm = Root.Q<Button>("profile-transfer-confirm");
            _cancel = Root.Q<Button>("profile-transfer-cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            RefreshLabels();

            _confirm.SubscribeCallback<ClickEvent>(_ => Answer(true)).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(_ => Answer(false)).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Answer(false)).AddTo(_disposables);
            Root.SubscribeBackdropClose(() => Answer(false)).AddTo(_disposables);

            _mode.RegisterValueChangedCallback(_ => RefreshWarning());
            _text.LanguageChanged.Subscribe(_ => RefreshLabels()).AddTo(_disposables);

            Hide();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            Answer(false);
            _disposables.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings?.SubscribeCancelWindow(() => Answer(false));
        }

        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();

            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
        }

        /// <summary> Asks which of the <paramref name="available"/> categories to export. Null when
        /// cancelled. </summary>
        public UniTask<ProfileTransferChoice> AskExportAsync(ProfileCategory available, CancellationToken token)
        {
            _importing = false;
            _title.text = _text.Get(ExportTitleKey);
            _message.text = _text.Get(ExportMessageKey);
            _confirm.text = _text.Get(ConfirmExportKey);
            _importOptions.style.display = DisplayStyle.None;

            return AskAsync(available, token);
        }

        /// <summary> Asks which categories of a peeked archive to import, and how. Null when cancelled. </summary>
        public UniTask<ProfileTransferChoice> AskImportAsync(ProfilePeek peek, ProfileCategory available,
            CancellationToken token)
        {
            _importing = true;
            _title.text = _text.Get(ImportTitleKey);
            _message.text = _text.Get(ImportMessageKey, peek.Manifest.CreatedUtc.ToLocalTime().ToString("g"),
                peek.Manifest.GameVersion, peek.FilesOf(ProfileCategory.All),
                FormatSize(peek.DeclaredBytesOf(ProfileCategory.All)));
            _confirm.text = _text.Get(ConfirmImportKey);
            _importOptions.style.display = DisplayStyle.Flex;
            _mode.index = (int)ProfileImportMode.Replace;

            // ON BY DEFAULT (decided with the author): the backup inside profile-backups/ dies with the
            // app on Android, so the copy the player can reach is the one worth having by default.
            _backupToFolder.SetValueWithoutNotify(true);
            RefreshWarning();

            return AskAsync(available, token);
        }

        private async UniTask<ProfileTransferChoice> AskAsync(ProfileCategory available, CancellationToken token)
        {
            Answer(false);

            foreach (var pair in _toggles)
            {
                var enabled = (available & pair.Key) != 0;
                pair.Value.SetEnabled(enabled);
                pair.Value.SetValueWithoutNotify(enabled && (OffByDefault & pair.Key) == 0);
            }

            Show();
            _pending = new UniTaskCompletionSource<ProfileTransferChoice>();

            using (token.Register(() => Answer(false)))
                return await _pending.Task;
        }

        private void RefreshLabels()
        {
            foreach (var pair in _toggles) pair.Value.label = _text.Get(KeyOf(pair.Key));

            _mode.choices = new List<string> { _text.Get(ModeReplaceKey), _text.Get(ModeMergeKey) };
            _backupToFolder.label = _text.Get(BackupToFolderKey);
            _cancel.text = _text.Get(CancelKey);
            _confirm.text = _text.Get(_importing ? ConfirmImportKey : ConfirmExportKey);
            RefreshWarning();
        }

        private void RefreshWarning() =>
            _warning.text = _text.Get(SelectedMode == ProfileImportMode.Merge ? WarningMergeKey : WarningReplaceKey);

        private ProfileImportMode SelectedMode =>
            _mode.index == (int)ProfileImportMode.Merge ? ProfileImportMode.Merge : ProfileImportMode.Replace;

        // Read BEFORE Hide, like LevelDeleteView: the controls are the answer.
        private void Answer(bool confirmed)
        {
            var pending = _pending;
            if (pending == null) return;

            _pending = null;

            ProfileTransferChoice choice = null;
            if (confirmed)
            {
                var categories = ProfileCategory.None;
                foreach (var pair in _toggles)
                    if (pair.Value.enabledSelf && pair.Value.value)
                        categories |= pair.Key;

                choice = new ProfileTransferChoice(categories, SelectedMode, _importing && _backupToFolder.value);
            }

            Hide();
            pending.TrySetResult(choice);
        }

        private static string NameOf(ProfileCategory category) => category.ToString().ToLowerInvariant();

        private static string KeyOf(ProfileCategory category) => category switch
        {
            ProfileCategory.Levels => LevelsKey,
            ProfileCategory.Statistics => StatisticsKey,
            ProfileCategory.Settings => SettingsKey,
            ProfileCategory.Library => LibraryKey,
            ProfileCategory.Backups => BackupsKey,
            ProfileCategory.Reports => ReportsKey,
            _ => RecordingsKey,
        };

        /// <summary> A size in the units a player reads. </summary>
        public static string FormatSize(long bytes)
        {
            const double kb = 1024d;
            if (bytes < kb) return bytes + " B";
            if (bytes < kb * kb) return (bytes / kb).ToString("0.#") + " KB";
            if (bytes < kb * kb * kb) return (bytes / (kb * kb)).ToString("0.#") + " MB";
            return (bytes / (kb * kb * kb)).ToString("0.##") + " GB";
        }
    }
}
