using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Shared.Localization;
using BH.Services.Shared.Levels;
using BH.Core.Models.Levels;
using BH.Core.Services;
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
    // THE SAME BROWSER THE MENU SHOWS. This used to be a near-identical copy of LevelsView -
    // same element names, same LevelPreview template, same `search` field whose handler was a
    // Debug.Log in both - and now both instance one LevelBrowser.uxml and drive one
    // LevelBrowserView. What is left here is what genuinely differed: the busy gate, the
    // unsaved-changes guard, and what choosing a row MEANS (open it for editing).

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

        private readonly CompositeDisposable _disposables;

        public EditorLevelsView(GameData gameData, EditorSettings editorSettings, ViewManager manager,
            LevelsExplorer levelsExplorer, LevelsCache levelsCache, EditorService editorService,
            LevelProtectionService protection, LocalizationService localization, BusyGateService busy,
            UnsavedChangesGuard unsavedChanges, ILocalizedText text,
            CopyLevelView copyLevel, LevelCopyService levelCopy, ContextMenuView contextMenu,
            LevelDeleteView levelDelete, LevelDeleteService levelDeleteService,
            IFieldInputOpener fieldInput, LaunchArgsService launchArgs,
            UpdateRequiredView updateRequired, KeybindingsService keybindings,
            LevelBrowserStates browserStates, LevelFiltersView filters, VisualElement root)
            : base(root)
        {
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

            _disposables = new CompositeDisposable(6);
        }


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

            // FIRST OF ALL, AHEAD EVEN OF THE COPY OFFER: a newer level is refused, not opened with a
            // warning - there is no copy of it this build could write that would not lose what it
            // cannot read. Answered off the metadata alone, so it costs nothing and arrives before
            // any wait.
            if (info.NewerThanThisBuild)
            {
                _updateRequired.Open(UpdateRequiredReason.Level);
                return;
            }

            // A LEVEL THE GAME SHIPS IS OFFERED AS A COPY INSTEAD, and the branch sits HERE - before
            // the unsaved-changes guard - for two reasons. It must run before EnsurePassphrase,
            // since a level that is only going to be copied must not be asked for a password; and
            // asking about unsaved work first would put two modals back to back in front of somebody
            // who may well answer Cancel to the first one. The copy path asks the guard itself, once
            // it knows the answer was Copy-and-open.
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

            if (!await EnsurePassphrase(info, token)) return;

            await _editorService.LoadLevelAsync(info, token);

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

        // NOTHING IS WRITTEN UNTIL THE ANSWER IS IN, and for Copy-and-open not until the unsaved
        // guard has agreed too: EditorService.CreateLevelAsync returns SILENTLY on a taken busy slot,
        // so writing the media first would leave a folder of resources with no level.* beside it -
        // the half-committed shape CreateLevelAsync's own header warns about.
        //
        // The busy slot itself is deliberately NOT taken around Copy-and-open: TryEnter is not
        // reentrant and CreateLevelAsync takes it first thing. Copy-only writes its documents
        // directly, so it holds the slot across the whole write.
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

        // THE OPEN LEVEL IS EXCLUDED, and that is a different code path rather than caution:
        // deleting the level this editor is holding means disposing it and pointing every panel at
        // nothing, which is what Level Settings > Dangerous Zone > Delete Level does through
        // EditorService. Doing it from the browser instead would leave the editor holding a level
        // whose folder is gone. The row stays visible and greyed - which actions exist on a surface
        // is part of learning it.
        // WHICH LEVEL IS OPEN IS THE SESSION'S ANSWER, NOT GAMEDATA'S, and it is asked again every
        // time a card's menu opens rather than decided once with the card. GameData's MetaInfo
        // outlives the editor scope - see EditorService.HasOpenLevel - so a session that opened
        // nothing still found the previous session's level described there, and greyed Delete for a
        // level that was not open at all.
        private bool CanDelete(LevelMetaInfo info)
        {
            if (!_levelsExplorer.IsRemovable(info)) return false;
            if (!_editorService.HasOpenLevel) return true;
            if (!_gameData.MetaInfo.IsValid() || !info.IsValid()) return true;

            return !_gameData.MetaInfo.Meta.LevelId.Equals(info.Meta.LevelId);
        }

        // THE UNSAVED-CHANGES GUARD IS DELIBERATELY NOT ASKED: it protects the level currently open,
        // and CanDelete has already refused that one, so nothing here can lose an edit in progress.
        //
        // No passphrase is asked for either. Deleting a level removes its folder, and being able to
        // read what is inside it is not what decides whether its owner may throw it away - asking
        // would mean a protected level whose password is lost could never be removed at all.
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

            RefreshBrowser();
            TryOpenLaunchTarget();
        }

        // `--editor --level x` lands here rather than in the menu's browser, and this is the one
        // place it can: the editor opens on this very tab, and opening a level for EDITING is a
        // different operation from playing it - it goes through EditorService, which owns the busy
        // slot and the unsaved-changes guard the load runner below already respects.
        private void TryOpenLaunchTarget()
        {
            if (!IsVisible) return;
            if (!_launchArgs.TryTakeLevel(_levelsCache.List, out var info)) return;

            _loadLevelRunner.CallAsync(info);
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

            // The browser has no button to grey out - a level is opened by choosing a ROW - so the
            // whole browser is what follows the busy slot. `EditorService.LoadLevelAsync` already
            // refuses while something else is writing, but a refusal the author cannot see reads as
            // a browser that stopped working.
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

            // A RESCAN RATHER THAN A FETCH, and this is the one host that needs it: the levels in
            // this list are the ones being EDITED, so between two openings of this panel a level
            // has been saved under a new name, copied, imported from an archive or deleted from
            // Level Settings > Dangerous Zone - none of which a fetch that only adds would show.
            // Doing it here rather than subscribing to each of those is what keeps one answer:
            // whatever happened while the panel was closed, what it opens with is what is on disk.
            Rescan();
        }

        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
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