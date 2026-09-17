using System.Collections.Generic;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Services.LevelArchive;
using BH.Services.GameEditor.Services;
using BH.Shared.Localization;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // Level deletion plus the level's own on-disk file format. The format rows live here rather than
    // beside the level's authored settings because rewriting a level in another format deletes the
    // file the old one left behind (FileLoaderService.SaveEnvelope) - it touches the files, not the
    // content. Nothing is reloaded by it: see EditorService.SaveLevelAs.
    public class LevelDangerousView : View
    {
        private readonly Button _deleteLevelOpen;
        private readonly Button _backupsOpen;
        private readonly LevelBackupsView _backups;
        private readonly ILocalizedText _loc;

        private readonly ViewManager _manager;
        private readonly EditorService _editor;
        private readonly UnsavedChangesGuard _unsavedChanges;
        private readonly GameData _gameData;

        // THE ONE DELETE WINDOW IN THE GAME, shared with both level browsers. This panel used to
        // declare its own inside LevelSettingsScreen.uxml, which meant the level currently open was
        // deleted by a different question - and without the two toggles - than every other level.
        private readonly LevelDeleteView _levelDelete;
        private readonly StatisticsService _statistics;

        private readonly DropdownField _levelFormat;
        private readonly DropdownField _metadataFormat;
        private readonly Button _levelFormatSave;
        private readonly Button _metadataFormatSave;

        private readonly ABFolderService _afterBeatFolders;
        private readonly UserLogger _userLogger;
        private readonly InteropReportView _interopReport;
        private readonly Button _afterBeatExport;
        private readonly Label _afterBeatExportStatus;
        private readonly VisualElement _afterBeatExportRow;
        private readonly BusyButtonView _afterBeatExportBusy;

        private readonly BusyGateService _busy;

        private readonly LevelArchiveService _archives;
        private readonly Label _archiveHeader;
        private readonly DropdownField _archiveMode;
        private readonly Label _archiveStatus;
        private readonly Button _archiveExport;
        private readonly VisualElement _archivePassphraseRow;
        private readonly TextField _archivePassphrase;
        private readonly AsyncRunner<ClickEvent> _archiveExportRunner;
        private readonly BusyButtonView _archiveExportBusy;

        private readonly TextField _protectPassword;
        private readonly Label _protectStatus;
        private readonly Button _protectApply;
        private readonly AsyncRunner<ClickEvent> _protectRunner;
        private readonly BusyButtonView _protectBusy;

        private readonly LevelCopyService _levelCopy;
        private readonly LocalizationService _localization;
        private readonly Label _copyLabel;
        private readonly Label _copyStatus;
        private readonly Button _copyRun;
        private readonly Button _copyOpen;
        private readonly AsyncRunner<ClickEvent> _copyRunner;
        private readonly AsyncRunner<ClickEvent> _copyOpenRunner;
        private readonly BusyButtonView _copyBusy;
        private readonly BusyButtonView _copyOpenBusy;

        private readonly AsyncRunner<ClickEvent> _deleteLevelRunner;
        private readonly AsyncRunner<ClickEvent> _levelFormatRunner;
        private readonly AsyncRunner<ClickEvent> _metadataFormatRunner;

        // The three buttons on this panel that write. Delete additionally raises the loading screen
        // (`EditorService`), which covers the whole panel - these only have to keep the press itself
        // from repeating, and say which button is the one running.
        private readonly BusyButtonView _deleteBusy;
        private readonly BusyButtonView _levelFormatBusy;
        private readonly BusyButtonView _metadataFormatBusy;

        private readonly CompositeDisposable _disposables;

        public LevelDangerousView(ViewManager manager, EditorService editor, GameData gameData,
            ABFolderService afterBeatFolders, LevelArchiveService archives, UserLogger userLogger,
            LevelBackupsView backups, InteropReportView interopReport,
            ILocalizedText loc, BusyGateService busy, LevelCopyService levelCopy,
            LocalizationService localization, UnsavedChangesGuard unsavedChanges,
            LevelDeleteView levelDelete, StatisticsService statistics,
            VisualElement root) : base(root)
        {
            _levelDelete = levelDelete;
            _statistics = statistics;
            _loc = loc;
            _levelCopy = levelCopy;
            _localization = localization;
            _afterBeatFolders = afterBeatFolders;
            _archives = archives;
            _userLogger = userLogger;
            _interopReport = interopReport;

            _deleteLevelOpen = root.Q<Button>("delete-level-open");
            _backupsOpen = root.Q<Button>("backups-open");
            _backups = backups;

            _manager = manager;
            _editor = editor;
            _unsavedChanges = unsavedChanges;
            _gameData = gameData;

            _levelFormat = root.Q<DropdownField>("level-format");
            _metadataFormat = root.Q<DropdownField>("metadata-format");
            _levelFormatSave = root.Q<Button>("level-format-save");
            _metadataFormatSave = root.Q<Button>("metadata-format-save");
            _afterBeatExport = root.Q<Button>("afterbeat-export");
            _afterBeatExportStatus = root.Q<Label>("afterbeat-export-status");
            _afterBeatExportRow = root.Q<VisualElement>("afterbeat-export-row");

            _archiveHeader = root.Q<Label>("archive-export-header");
            _archiveMode = root.Q<DropdownField>("archive-export-mode");
            _archiveStatus = root.Q<Label>("archive-export-status");
            _archiveExport = root.Q<Button>("archive-export");
            _archivePassphraseRow = root.Q<VisualElement>("archive-export-passphrase-row");
            _archivePassphrase = root.Q<TextField>("archive-export-passphrase");

            _protectPassword = root.Q<TextField>("protect-level-password");
            _protectStatus = root.Q<Label>("protect-level-status");
            _protectApply = root.Q<Button>("protect-level-apply");

            // NOT `copy-level-*`: those names are taken by the modal EditorLevelsView opens over the
            // OTHER settings screen, and both screens hang off one panel root - the modal's view
            // resolves its buttons from that root, and this screen is instanced BEFORE it, so a
            // shared name here would hand the modal these buttons instead of its own.
            _copyLabel = root.Q<Label>("level-copy-label");
            _copyStatus = root.Q<Label>("level-copy-status");
            _copyRun = root.Q<Button>("level-copy-run");
            _copyOpen = root.Q<Button>("level-copy-open");

            _busy = busy;

            _deleteLevelRunner = new AsyncRunner<ClickEvent>(DeleteLevel);
            _levelFormatRunner = new AsyncRunner<ClickEvent>(SaveLevelFormat);
            _metadataFormatRunner = new AsyncRunner<ClickEvent>(SaveMetadataFormat);
            _deleteBusy = new BusyButtonView(busy, _deleteLevelOpen);
            _levelFormatBusy = new BusyButtonView(busy, _levelFormatSave);
            _metadataFormatBusy = new BusyButtonView(busy, _metadataFormatSave);

            // These two are the only buttons on this panel that can be unusable for a reason of their
            // own (neither export exists off-platform), so they are the two that hand their
            // availability to the wrapper instead of writing `SetEnabled` beside it - see
            // BusyButtonView's own header for what the two writers did to each other.
            _afterBeatExportBusy = new BusyButtonView(busy, _afterBeatExport,
                () => _afterBeatFolders.IsSupported);

            _archiveExportRunner = new AsyncRunner<ClickEvent>(ExportArchive);
            _archiveExportBusy = new BusyButtonView(busy, _archiveExport, () => _archives.IsSupported);

            _protectRunner = new AsyncRunner<ClickEvent>(ApplyProtection);
            _protectBusy = new BusyButtonView(busy, _protectApply);

            _copyRunner = new AsyncRunner<ClickEvent>(CopyLevel);
            _copyOpenRunner = new AsyncRunner<ClickEvent>(CopyLevelAndOpen);
            _copyBusy = new BusyButtonView(busy, _copyRun);
            _copyOpenBusy = new BusyButtonView(busy, _copyOpen);

            _disposables = new CompositeDisposable(12);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _deleteLevelOpen.SubscribeCallback<ClickEvent>(_deleteLevelRunner.CallAsync).AddTo(_disposables);
            _backupsOpen.SubscribeCallback<ClickEvent>(BackupsOpen).AddTo(_disposables);
            _levelFormatSave.SubscribeCallback<ClickEvent>(_levelFormatRunner.CallAsync).AddTo(_disposables);
            _metadataFormatSave.SubscribeCallback<ClickEvent>(_metadataFormatRunner.CallAsync).AddTo(_disposables);
            _afterBeatExport.SubscribeCallback<ClickEvent>(ExportToAfterBeat).AddTo(_disposables);
            _archiveExport.SubscribeCallback<ClickEvent>(OnArchiveExportClicked).AddTo(_disposables);
            _archiveMode.SubscribeCallbackValue<string>(_ => RefreshPassphraseRow()).AddTo(_disposables);
            _protectApply.SubscribeCallback<ClickEvent>(_protectRunner.CallAsync).AddTo(_disposables);
            _copyRun.SubscribeCallback<ClickEvent>(_copyRunner.CallAsync).AddTo(_disposables);
            _copyOpen.SubscribeCallback<ClickEvent>(_copyOpenRunner.CallAsync).AddTo(_disposables);

            // The row's own caption is the one text on this panel a view fills rather than a binding,
            // because the two buttons beside it are the modal's own entries reused - so the caption
            // has to follow the language the same way they do, and a binding cannot be given a key.
            RefreshCopyCaption();
            _loc.LanguageChanged.Subscribe(_ => RefreshCopyCaption()).AddTo(_disposables);

            // The export row's own caption and its mode list are filled the same way and for the
            // same reason - UXML binds a `text` but cannot bind a `choices`, so seven localized
            // entries cannot be declared there at all. They were hard-coded English while there
            // were four of them and an author could recognise them anyway.
            RefreshExportModes();
            _loc.LanguageChanged.Subscribe(_ => RefreshExportModes()).AddTo(_disposables);

            _deleteBusy.Register().AddTo(_disposables);
            _levelFormatBusy.Register().AddTo(_disposables);
            _metadataFormatBusy.Register().AddTo(_disposables);
            _afterBeatExportBusy.Register().AddTo(_disposables);
            _archiveExportBusy.Register().AddTo(_disposables);
            _protectBusy.Register().AddTo(_disposables);
            _copyBusy.Register().AddTo(_disposables);
            _copyOpenBusy.Register().AddTo(_disposables);

            _deleteLevelRunner.AddTo(_disposables);
            _levelFormatRunner.AddTo(_disposables);
            _metadataFormatRunner.AddTo(_disposables);
            _archiveExportRunner.AddTo(_disposables);
            _protectRunner.AddTo(_disposables);
            _copyRunner.AddTo(_disposables);
            _copyOpenRunner.AddTo(_disposables);
        }

        private void RefreshCopyCaption() => _copyLabel.text = _loc.Get(CopyLevelKey);

        // ONE KEY PER LevelExportMode, KEYED BY THE MODE rather than by its position. What an
        // author sees in which order is LevelExportModeExtensions.DisplayOrder, in the SDK beside
        // the enum itself - so a row moves there, once, instead of here and there and out of step.
        private static string ExportModeKey(LevelExportMode mode)
        {
            switch (mode)
            {
                case LevelExportMode.FolderProtectedLevel:
                    return "settings_level-settings_export-mode_folder-protected";
                case LevelExportMode.TarGz:
                    return "settings_level-settings_export-mode_targz";
                case LevelExportMode.TarGzProtected:
                    return "settings_level-settings_export-mode_targz-protected";
                case LevelExportMode.Zip:
                    return "settings_level-settings_export-mode_zip";
                case LevelExportMode.ZipProtected:
                    return "settings_level-settings_export-mode_zip-protected";
                case LevelExportMode.ZipEncrypted:
                    return "settings_level-settings_export-mode_zip-encrypted";
                default:
                    return "settings_level-settings_export-mode_folder";
            }
        }

        private void RefreshExportModes()
        {
            _archiveHeader.text = _loc.Get("settings_level-settings_export-section");

            // Rewriting `choices` RESETS `index`, and that index is the only state this row keeps -
            // so an author who picked "zip + password" and then changed the language would find
            // themselves back on "folder" without being told.
            var selected = _archiveMode.index;

            var order = LevelExportModeExtensions.DisplayOrder;
            var choices = new List<string>(order.Count);
            foreach (var mode in order) choices.Add(_loc.Get(ExportModeKey(mode)));

            _archiveMode.choices = choices;
            _archiveMode.index = selected >= 0 && selected < choices.Count ? selected : 0;
        }

        // Both dropdowns show what the files on disk ACTUALLY are, so they are pushed on every show:
        // creating, loading or converting a level all move MetaInfo behind this screen's back, and a
        // stale dropdown here would offer to "convert" a level to the format it is already in.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            RefreshFormats();
        }

        private void RefreshFormats()
        {
            _levelFormat.index = SerializationModeUtils.ToIndex(_gameData.MetaInfo.LevelFormat);
            _metadataFormat.index = SerializationModeUtils.ToIndex(_gameData.MetaInfo.MetaFormat);

            // Only the two STATUS lines are written here; whether either button is usable is its
            // BusyButtonView's answer now, and asking it to re-apply is how this screen says so.
            // The Afterbeat row is not here at all where the interop cannot run - see
            // Utils/ABInteropSurface for why this one is hidden while the archive export below
            // still says so in words.
            ABInteropSurface.Gate(_afterBeatFolders.IsSupported, _afterBeatExportRow);
            _afterBeatExportBusy.Refresh();
            _afterBeatExportStatus.text = string.Empty;

            _archiveExportBusy.Refresh();
            _archiveStatus.text = _archives.IsSupported
                ? string.Empty
                : _loc.Get("editor_export_unsupported-platform");

            RefreshPassphraseRow();
            RefreshProtection();

            // The name of the LAST copy, which belongs to the level that was open when it was made -
            // so it is cleared on every show rather than left standing over a different level.
            _copyStatus.text = string.Empty;
        }

        // The status says what the level IS, not what the field holds: the field is where a NEW
        // password is typed, and leaving it empty is how protection is removed - so a field echoing
        // the current state would have to lie about one of the two.
        private void RefreshProtection()
        {
            _protectPassword.value = string.Empty;
            _protectStatus.text = _gameData.MetaInfo.LevelProtected
                ? _loc.Get("editor_protection_set")
                : string.Empty;
        }

        // The passphrase row exists only for the two modes that have anything to do with one. It is
        // hidden rather than disabled: a greyed field beside three modes that never use it reads as
        // something the author has failed to fill in.
        private void RefreshPassphraseRow()
        {
            var needed = SelectedExportMode().IsProtected();

            _archivePassphraseRow.style.display =
                new StyleEnum<DisplayStyle>(needed ? DisplayStyle.Flex : DisplayStyle.None);
        }

        private LevelExportMode SelectedExportMode() =>
            LevelExportModeExtensions.FromIndex(_archiveMode.index);

        private const string ArchiveExportName = "Level export";

        // CHECKED IN FRONT OF THE RUNNER as well as inside it, and the two answer different halves.
        // `AsyncRunner.CallAsync` cancels the run in flight BEFORE it invokes the body, so a gate
        // that only sits inside the body would let a second press abandon an export that is already
        // writing and then refuse to replace it - strictly worse than refusing the press outright.
        // The button's own BusyButtonView greys it the moment the slot is taken, so this is the
        // second lock rather than the first; it costs one comparison and does not depend on the
        // panel being in the state that greys it.
        private void OnArchiveExportClicked(ClickEvent evt)
        {
            if (_busy.IsBusy) return;
            _archiveExportRunner.CallAsync(evt);
        }

        // Writes the level out as an archive - a folder or one .tar.gz, either of them optionally
        // behind a passphrase. It belongs beside the Afterbeat export for the same reason that one
        // is here: it touches FILES rather than content, and writes them outside the game's folders.
        //
        // Everything heavy happens off the main thread inside the service; what is left here is the
        // three things a view owes the author - which button is busy, where the file went, and what
        // could not travel with it.
        private async UniTask ExportArchive(ClickEvent evt, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return;

            var mode = SelectedExportMode();
            var passphrase = mode.IsProtected() ? _archivePassphrase.value : null;

            if (mode.IsProtected() && string.IsNullOrEmpty(passphrase))
            {
                _archiveStatus.text = _loc.Get("editor_archive_needs-passphrase");
                _userLogger.WarnKey("editor_archive_needs-passphrase");
                return;
            }

            // TAKEN, NOT ONLY CHECKED, exactly as the Afterbeat export below does. This was the one
            // write path on the panel that never entered the gate, so its own BusyButtonView never
            // greyed it and a second press reached `AsyncRunner`, which answers by CANCELLING the
            // first - mid-WriteArchiveAsync, with the destination already truncated by
            // FileMode.Create, leaving an archive that looks finished and is not.
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            var outcome = await _archives.ExportAsync(_gameData.Level, _gameData.MetaInfo, mode,
                passphrase?.ToCharArray(), token);

            if (outcome.WasCancelled)
            {
                _archiveStatus.text = _loc.Get("editor_archive_export-cancelled");
                return;
            }

            if (!outcome.Succeeded)
            {
                _archiveStatus.text = outcome.Error;
                _userLogger.Error(outcome.Error);
                return;
            }

            _archiveStatus.text = outcome.Destination;
            _userLogger.InfoKey("editor_archive_exported", outcome.Destination);

            if (outcome.Report == null || outcome.Report.IsClean)
            {
                _userLogger.InfoKey("editor_archive_lossless");
                return;
            }

            _userLogger.Warn(InteropTextService.Summary(outcome.Report, ArchiveExportName));
            _interopReport.Open(outcome.Report, ArchiveExportName);
        }

        // Adding, changing and removing a password are one press, and which of the three it is is
        // decided by whether the field is empty. There is no confirmation: the level is written
        // either way, nothing is destroyed, and the author can press it again with the old password
        // to put things back - provided they still have it, which is what the hint says out loud.
        private async UniTask ApplyProtection(ClickEvent evt, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return;

            // SetProtection WRITES THE LEVEL, so it commits whatever is unsaved along with the
            // password - silently, before this asked. It is the level's own content being written,
            // which is exactly the decision the author has to be the one to take.
            if (!await _unsavedChanges.ConfirmReplaceAsync(token)) return;

            await _editor.SetProtection(_protectPassword.value, token);
            RefreshProtection();
        }

        private const string CopyLevelKey = "settings_level-settings_copy-level";
        private const string CopiedKey = "editor_copy-level_copied";

        // COPYING THE LEVEL THAT IS OPEN, which is a "save a copy" and not a duplicate of the folder:
        // the copy carries what the author is looking at, unsaved edits included, and the level that
        // stays open keeps whatever was last written to it - see LevelCopyService's own header. It is
        // on this tab because it writes FILES, a whole level folder of them, rather than content.
        //
        // NOTHING IS DESTRUCTIVE HERE, unlike the two rows above it: the original is read and left
        // alone, so neither button asks first. The unsaved-changes guard is likewise not consulted -
        // there is nothing to lose, since the edits are exactly what the copy is made of.
        private async UniTask CopyLevel(ClickEvent evt, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return;

            // Held across the whole write, exactly as the Afterbeat export holds it: this path writes
            // the two documents itself, so a save starting underneath it would race the folder it is
            // still filling.
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            var copy = await _levelCopy.CopyAsync(_gameData.MetaInfo, _gameData.Level, token);
            if (!copy.IsValid())
            {
                // The service logs WHY - an unreadable source, a folder that could not be made - and
                // the status is cleared rather than left saying a copy that failed was made.
                _copyStatus.text = string.Empty;
                return;
            }

            await _levelCopy.WriteDocumentsAsync(copy, token);

            var name = _localization.Resolve(copy.MetaInfo.Meta.LevelName);
            _copyStatus.text = name;
            _userLogger.InfoKey(CopiedKey, name);
        }

        // The copy is opened through the ordinary create path, which takes the busy slot first thing -
        // so this one only CHECKS it. TryEnter is not reentrant, the same reasoning EditorLevelsView
        // .OfferCopy records for the builtin half of this feature.
        private async UniTask CopyLevelAndOpen(ClickEvent evt, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return;
            if (_busy.IsBusy) return;

            // The same guard EditorLevelsView.OfferCopy puts in front of the builtin half of this
            // feature. It was missing here alone, so the one copy path reached from the Dangerous
            // Zone threw the open level's edits away without asking.
            if (!await _unsavedChanges.ConfirmReplaceAsync(token)) return;

            var copy = await _levelCopy.CopyAsync(_gameData.MetaInfo, _gameData.Level, token);
            if (!copy.IsValid()) return;

            // CreateLevelAsync writes both documents itself, so this path never calls
            // WriteDocumentsAsync - see LevelCopyService.Copy.
            await _editor.CreateLevelAsync(copy.Level, copy.MetaInfo.Meta,
                copy.MetaInfo.LevelFormat, copy.MetaInfo.MetaFormat, token);

            var name = _localization.Resolve(copy.MetaInfo.Meta.LevelName);
            _userLogger.InfoKey(CopiedKey, name);

            // Straight back to the editor, which is now showing the copy. Nothing is shown in its
            // place, unlike after a delete: there IS a level open.
            _manager.Hide<LevelSettingsView>();
        }

        private const string ExportName = "Afterbeat export";

        // Writes the level out as an Afterbeat level folder. It belongs on this tab for the same
        // reason the format dropdowns do: it touches FILES rather than content, and it writes them
        // somewhere outside the game's own folders. What it CANNOT carry is not a footnote - the
        // console gets the one line that says how much, and the report window gets what.
        // It TAKES the busy slot rather than only checking it, for the reason every other write path
        // here does: a disabled button is an affordance and nothing more, and this one is reachable
        // while a save is already running through any path that does not go near it. The whole write
        // is synchronous, so the slot is held for exactly as long as the native picker and the write
        // take - what it buys is the other direction, a save that cannot start underneath an export.
        private async void ExportToAfterBeat(ClickEvent evt)
        {
            if (!_gameData.ValidLevel) return;
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            var outcome = await _afterBeatFolders.PickAndWriteAsync(_gameData.Level, _gameData.MetaInfo.Meta);
            var report = outcome.Report;
            if (!outcome.Written)
            {
                _afterBeatExportStatus.text = _loc.Get("editor_afterbeat_export-cancelled");
                return;
            }

            var folder = outcome.Folder;
            _afterBeatExportStatus.text = folder;
            _userLogger.InfoKey("editor_afterbeat_exported", folder);

            if (report == null || report.IsClean)
            {
                _userLogger.InfoKey("editor_afterbeat_lossless");
                return;
            }

            // The conversion SUMMARY stays English - it is the Afterbeat interop report, which is
            // read in bug reports (LOCALIZATION_HISTORY §6) - while the sentence this project adds
            // after it is ours and takes a key.
            _userLogger.Warn(InteropTextService.Summary(report, ExportName) + " " +
                             _loc.Get("editor_export_song-not-copied"));
            _interopReport.Open(report, ExportName);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        // The browser is a MODAL of this screen rather than a tab of it, and is opened from here
        // because restoring belongs where deleting does: it is the other operation that replaces
        // the level's own file with something else.
        private void BackupsOpen(ClickEvent evt) => _backups.Open();

        // BOTH FORMAT BUTTONS WRITE THE MODEL IN MEMORY, unsaved edits included, and neither used to
        // say so or clear the dirty flag afterwards - so the file gained work the editor still
        // reported as unsaved. Asking first makes the two agree whichever answer is given: Save
        // writes and clears, Discard reloads nothing but is an answer the author gave.
        private async UniTask SaveLevelFormat(ClickEvent evt, CancellationToken token)
        {
            if (!await _unsavedChanges.ConfirmReplaceAsync(token)) return;

            await _editor.SaveLevelAs(SerializationModeUtils.FromIndex(_levelFormat.index), token);
            RefreshFormats();
        }

        private async UniTask SaveMetadataFormat(ClickEvent evt, CancellationToken token)
        {
            if (!await _unsavedChanges.ConfirmReplaceAsync(token)) return;

            await _editor.SaveMetaAs(SerializationModeUtils.FromIndex(_metadataFormat.index), token);
            RefreshFormats();
        }

        // THE ID IS TAKEN BEFORE THE DELETE, because EditorService.Delete disposes the level and
        // clears the meta it was read from - the statistics and backups this level owns could not be
        // named afterwards. Both go AFTER the folder, so a process that dies midway leaves orphans
        // the Settings cleanup sweeps rather than a level that plays and has lost its history.
        //
        // The busy slot is checked in front of the runner and TAKEN inside EditorService.Delete:
        // AsyncRunner.CallAsync cancels the run in flight before invoking the body, so a gate only
        // inside the body would let a second press abandon a delete already under way.
        private async UniTask DeleteLevel(ClickEvent evt, CancellationToken token)
        {
            if (_gameData.MetaInfo.IsNotValid()) return;
            if (_busy.IsBusy) return;

            var levelId = _gameData.MetaInfo.Meta.LevelId;
            var name = _localization.Resolve(_gameData.MetaInfo.Meta.LevelName);

            var answer = await _levelDelete.AskAsync(name, token);
            if (!answer.Confirmed) return;

            await _editor.Delete();

            if (answer.DeleteStatistics) await _statistics.DeleteLevelAsync(levelId);
            if (answer.DeleteBackups) await LevelBackupService.DeleteBackups(levelId);

            _manager.Hide<LevelSettingsView>();
            _manager.Show<EditorSettingsView>();
        }
    }
}