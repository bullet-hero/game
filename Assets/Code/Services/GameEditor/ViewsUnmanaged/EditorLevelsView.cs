using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Shared.Localization;
using BH.Services.Shared.Performance;
using BH.Services.Shared.Levels;
using BH.Core.Models.Levels;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Versions;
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
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // The same LevelBrowser.uxml and LevelBrowserView as the menu; what differs is the busy gate, the
    // unsaved-changes guard and what choosing a row means (open for editing).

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

        private readonly LoadingImageView _loadingImageView;

        private readonly LevelBrowserView _browser;

        // See LevelsExplorer.Sources: injecting this list into a child scope yields an empty one.
        private readonly LevelsExplorer _levelsExplorer;
        private readonly CopyLevelView _copyLevel;
        private readonly LevelCopyService _levelCopy;

        // The delete pair, both app-wide: the menu's own browser deletes a level through exactly
        // these two, so one question and one set of consequences serve both screens.
        private readonly LevelDeleteView _levelDelete;
        private readonly LevelDeleteService _levelDeleteService;
        private readonly AsyncRunner<LevelMetaInfo> _deleteLevelRunner;

        private readonly LaunchArgsService _launchArgs;

        // The app-wide update window: a newer level is refused through it, never opened.
        private readonly UpdateRequiredView _updateRequired;

        // App-wide and never adopted: the question asked before a missing document is recreated.
        private readonly DangerousActionView _dangerousAction;
        private readonly UserLogger _logger;
        private readonly ILocalizedText _text;

        private readonly CompositeDisposable _disposables;

        public EditorLevelsView(GameData gameData, EditorSettings editorSettings, ViewManager manager,
            LevelsExplorer levelsExplorer, LevelsCache levelsCache, EditorService editorService,
            LevelProtectionService protection, LocalizationService localization, BusyGateService busy,
            UnsavedChangesGuard unsavedChanges, ILocalizedText text,
            CopyLevelView copyLevel, LevelCopyService levelCopy, ContextMenuView contextMenu,
            LevelDeleteView levelDelete, LevelDeleteService levelDeleteService,
            IFieldInputOpener fieldInput, LaunchArgsService launchArgs,
            UpdateRequiredView updateRequired, KeybindingsService keybindings,
            LevelBrowserStates browserStates, LevelFiltersView filters, DangerousActionView dangerousAction,
            UserLogger logger, DeviceProfileService deviceProfiles, VisualElement root)
            : base(root)
        {
            _dangerousAction = dangerousAction;
            _logger = logger;
            _text = text;
            _updateRequired = updateRequired;
            _launchArgs = launchArgs;
            _levelDelete = levelDelete;
            _levelDeleteService = levelDeleteService;
            _deleteLevelRunner = new AsyncRunner<LevelMetaInfo>(DeleteLevel);
            _busy = busy;
            _unsavedChanges = unsavedChanges;
            _localization = localization;
            _localizationForPrompt = localization;
            _protection = protection;
            _passphrase = new LevelPassphraseView(root.Q<VisualElement>("level-passphrase"), fieldInput, keybindings);
            _gameData = gameData;
            _editorSettings = editorSettings;
            _manager = manager;
            _levelsCache = levelsCache;
            _editorService = editorService;

            _levelsExplorerFetchRunner = new AsyncRunner(levelsExplorer.Fetch);
            _loadLevelRunner = new AsyncRunner<LevelMetaInfo>(LoadLevel);

            _levelsExplorer = levelsExplorer;
            _copyLevel = copyLevel;
            _levelCopy = levelCopy;

            _loadingImageView = new LoadingImageView(root.Q("loading-image"));

            // The hold's two numbers are the editor's own, which is where they were authored and
            // where the author can already find them - one gesture, one tuning.
            var selection = gameData.Settings.GameEditor.Selection;
            _browser = new LevelBrowserView(root.Q("level-browser"), text, localization,
                contextMenu, browserStates.Get(LevelBrowserHost.Editor), filters,
                selection.LongPressDelay, selection.LongPressMoveThreshold);
            _browser.SetPerformanceSource(meta => deviceProfiles.BandOf(meta, gameData.Settings));

            _disposables = new CompositeDisposable(6);
        }


        // Passphrase asked BEFORE the load and cached, so downstream opens the level unaware; a declined
        // prompt leaves the browser as it was; a WRONG cached one is forgotten so the next click asks again.
        private async UniTask LoadLevel(LevelMetaInfo info, CancellationToken token)
        {
            // Both asked BEFORE the passphrase prompt, and in this order: a load that is going to be
            // refused must not ask for a password first, and neither must one the author is about to
            // call off because the level they have open is not saved.
            if (_busy.IsBusy) return;

            // First, ahead even of the copy offer: a newer level is refused, not opened with a warning - no
            // copy this build writes would keep what it cannot read. Answered off metadata alone.
            if (info.NewerThanThisBuild)
            {
                _updateRequired.Open(UpdateRequiredReason.Level);
                return;
            }

            // Nothing to read and nowhere to write: a read-only level with no level file has no way back.
            if (info.LevelMissing && !_levelsExplorer.IsWritable(info))
            {
                _logger.WarnKey("editor_level_missing-readonly");
                return;
            }

            // A shipped level is offered as a copy BEFORE the unsaved guard: it must precede EnsurePassphrase
            // (a copy asks for no password) and avoid two back-to-back modals; the copy path asks the guard
            // itself.
            if (!_levelsExplorer.IsWritable(info))
            {
                // The metadata did not say so, and the document still is: the copy's own read is
                // what finds out.
                try
                {
                    await OfferCopy(info, token);
                }
                catch (NewerGenerationException)
                {
                    _updateRequired.Open(UpdateRequiredReason.Level);
                }

                return;
            }

            if (!await _unsavedChanges.ConfirmReplaceAsync(token)) return;

            if (info.MetaMissing || info.LevelMissing)
            {
                await RepairAndOpen(info, token);
                return;
            }

            if (!await EnsurePassphrase(info, token)) return;

            await _editorService.LoadLevelAsync(info, token);
            OnLoadFinished(info);
        }

        // Every question is asked here, before EditorService takes the busy slot (it is not reentrant).
        private async UniTask RepairAndOpen(LevelMetaInfo info, CancellationToken token)
        {
            FileInfo backup = null;
            if (info.LevelMissing)
            {
                var backups = LevelBackupService.GetBackups(info.Meta.LevelId);
                if (backups.Count > 0) backup = backups[0];
            }

            string message;
            if (info.MetaMissing) message = _text.Get("editor_level_repair-meta");
            else if (backup != null) message = _text.Get("editor_level_repair-level-backup", backup.Name);
            else message = _text.Get("editor_level_repair-level-empty");

            if (!await _dangerousAction.AskAsync(message, token)) return;

            var protectedBackup = backup != null
                && backup.Name.EndsWith(FileNames.EncryptedExtension, StringComparison.Ordinal);
            if (!await EnsurePassphrase(info, token, force: protectedBackup)) return;

            await _editorService.RepairLevelAsync(info, backup, token);
            OnLoadFinished(info);
        }

        private void OnLoadFinished(LevelMetaInfo info)
        {
            if (_editorService.LastLoadResult == ProtectedLoadResult.WrongPassphrase)
            {
                _protection.Forget(info.Meta.LevelId);
                return;
            }

            // The backstop for a level whose metadata did not claim a newer generation and whose
            // document is newer anyway.
            if (_editorService.LastLoadResult == ProtectedLoadResult.Newer)
            {
                _updateRequired.Open(UpdateRequiredReason.Level);
                return;
            }

            if (_editorService.LastLoadResult != ProtectedLoadResult.Ok) return;

            _manager.Hide<EditorSettingsView>();
        }

        // Nothing is written until the answer is in (and, for Copy-and-open, the guard agreed):
        // CreateLevelAsync returns silently on a taken busy slot, leaving media with no level.*. The slot is
        // NOT taken around Copy-and-open (TryEnter is not reentrant); Copy-only holds it.
        private async UniTask OfferCopy(LevelMetaInfo info, CancellationToken token)
        {
            var name = _localizationForPrompt.Resolve(info.Meta.LevelName);
            var answer = await _copyLevel.AskAsync(name, token);
            if (answer == CopyLevelAnswer.Cancel) return;

            if (answer == CopyLevelAnswer.CopyAndOpen)
            {
                if (!await _unsavedChanges.ConfirmReplaceAsync(token)) return;
                if (_busy.IsBusy) return;

                var opened = await _levelCopy.CopyAsync(info, token);
                if (!opened.IsValid()) return;

                await _editorService.CreateLevelAsync(opened.Level, opened.MetaInfo.Meta,
                    opened.MetaInfo.LevelFormat, opened.MetaInfo.MetaFormat, token);

                _manager.Hide<EditorSettingsView>();
                return;
            }

            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            var copy = await _levelCopy.CopyAsync(info, token);
            if (!copy.IsValid()) return;

            await _levelCopy.WriteDocumentsAsync(copy, token);

            // The browser is rebuilt so the copy appears under the player's own source, where the
            // author is about to look for it.
            await _levelsExplorerFetchRunner.CallTaskAsync();
        }

        // The open level is excluded: deleting it means disposing it, which Level Settings > Dangerous Zone
        // does via EditorService. Asked per menu opening, as GameData's MetaInfo outlives the editor scope
        // (EditorService.HasOpenLevel).
        private bool CanDelete(LevelMetaInfo info)
        {
            if (!_levelsExplorer.IsRemovable(info)) return false;
            if (!_editorService.HasOpenLevel) return true;
            if (!_gameData.MetaInfo.IsValid() || !info.IsValid()) return true;

            return !_gameData.MetaInfo.Meta.LevelId.Equals(info.Meta.LevelId);
        }

        // No unsaved guard (CanDelete refused the open level) and no passphrase: a protected level whose
        // password is lost must still be removable.
        private async UniTask DeleteLevel(LevelMetaInfo info, CancellationToken token)
        {
            if (!info.IsValid()) return;
            if (_busy.IsBusy) return;

            var name = info.NewerFile ? info.LevelDirectory.Name : _localizationForPrompt.Resolve(info.Meta.LevelName);
            var answer = await _levelDelete.AskAsync(name, token, !_levelsExplorer.IsWritable(info));
            if (!answer.Confirmed) return;

            await _levelDeleteService.DeleteAsync(info, answer.DeleteStatistics,
                answer.DeleteBackups, token);
        }

        private async UniTask<bool> EnsurePassphrase(LevelMetaInfo info, CancellationToken token,
            bool force = false)
        {
            if (!info.LevelProtected && !force) return true;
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

            RefreshBrowser();
            TryOpenLaunchTarget();
        }

        // `--editor --level x` lands here: opening for EDITING goes through EditorService, which owns the
        // busy slot and the unsaved guard.
        private void TryOpenLaunchTarget()
        {
            if (!IsVisible) return;
            if (!_launchArgs.TryTakeLevel(_levelsCache.List, out var info)) return;

            _loadLevelRunner.CallAsync(info);
        }

        private void RefreshBrowser()
            => _browser.Refresh(_levelsCache.List, _levelsCache.SourceOf, _levelsCache.ConfidenceOf);

        // The cache is dropped first: Fetch only ADDS, so a deleted folder stays listed. Clear(MetaInfo)
        // keeps the held level's meta, so nothing points at a disposed texture.
        private void Rescan()
        {
            _levelsCache.Clear(_gameData.MetaInfo);
            _levelsExplorerFetchRunner.CallAsync();
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            var sources = _levelsExplorer.Sources;
            var ids = new List<string>(sources.Count);
            foreach (var source in sources) ids.Add(source.Id);
            _browser.Register(ids).AddTo(_disposables);

            _browser.RefreshRequested += RefreshBrowser;
            _browser.RescanRequested += Rescan;
            _browser.Chosen.Subscribe(info => _loadLevelRunner.CallAsync(info)).AddTo(_disposables);

            _browser.SetDeletePolicy(CanDelete);
            _browser.DeleteRequested.Subscribe(info => _deleteLevelRunner.CallAsync(info))
                .AddTo(_disposables);

            // The whole browser follows the busy slot (a level opens by choosing a ROW, so no button to
            // grey): LoadLevelAsync refuses silently, which reads as a stopped browser.
            _busy.Changed.Subscribe(busy => Root.SetEnabled(!busy)).AddTo(_disposables);
            Root.SetEnabled(!_busy.IsBusy);

            _levelsCache.EntriesUpdated.Subscribe(_ => LevelsCacheOnEntriesUpdated()).AddTo(_disposables);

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

            _browser.ApplyDefaultLayout(_gameData.Settings.GameEditor.Interface.LevelsLayout);

            // A RESCAN, not a fetch: these levels are being edited (saved under a new name, copied, imported,
            // deleted elsewhere). Whatever happened while the panel was closed, it opens with what is on
            // disk.
            Rescan();
        }

        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();

            // The card menu lives in the panel's overlay-host and survives this screen, so it has to
            // be told to go.
            _browser.CloseMenu();

            _loadingImageView.Hide();
            _levelsExplorerFetchRunner.Cancel();
            _levelsCache.Clear(_gameData.MetaInfo);
        }
    }
}