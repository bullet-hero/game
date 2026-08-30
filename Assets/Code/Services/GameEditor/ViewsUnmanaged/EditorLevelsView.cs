using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Shared.Localization;
using BH.Services.Shared.Levels;
using BH.Core.Models.Levels;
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
        private readonly OrientationService _orientation;
        // See LevelsExplorer.Sources: injecting this list into a child scope yields an empty one.
        private readonly LevelsExplorer _levelsExplorer;
        private readonly CopyLevelView _copyLevel;
        private readonly LevelCopyService _levelCopy;

        private readonly CompositeDisposable _disposables;

        public EditorLevelsView(GameData gameData, EditorSettings editorSettings, ViewManager manager,
            LevelsExplorer levelsExplorer, LevelsCache levelsCache, EditorService editorService,
            LevelProtectionService protection, LocalizationService localization, BusyGateService busy,
            UnsavedChangesGuard unsavedChanges, ILocalizedText text, OrientationService orientation,
            CopyLevelView copyLevel, LevelCopyService levelCopy,
            VisualElement root)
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

            _orientation = orientation;
            _levelsExplorer = levelsExplorer;
            _copyLevel = copyLevel;
            _levelCopy = levelCopy;

            _loadingImageView = new LoadingImageView(root.Q("loading-image"));
            _browser = new LevelBrowserView(root.Q("level-browser"), text, localization);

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

            // A LEVEL THE GAME SHIPS IS OFFERED AS A COPY INSTEAD, and the branch sits HERE - before
            // the unsaved-changes guard - for two reasons. It must run before EnsurePassphrase,
            // since a level that is only going to be copied must not be asked for a password; and
            // asking about unsaved work first would put two modals back to back in front of somebody
            // who may well answer Cancel to the first one. The copy path asks the guard itself, once
            // it knows the answer was Copy-and-open.
            if (!IsWritable(info)) { await OfferCopy(info, token); return; }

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

        // TWO QUESTIONS, and the order matters. `ILevelSource.IsWritable` is the general answer -
        // asking it rather than testing for "is this builtin" is what makes a workshop folder behave
        // correctly on the day one appears, with no second branch - but it depends on the level
        // being ATTRIBUTED to a source, which is scan state and can be absent. The folder is the
        // fact that cannot be absent, so it is checked first.
        //
        // A level that has a folder and no resolvable source is treated as writable, which is what a
        // local level is.
        private bool IsWritable(LevelMetaInfo info)
        {
            // THE STRUCTURAL HALF FIRST. A level with no folder cannot be written to whatever any
            // source says, and unlike the attribution below it cannot go missing - everything under
            // EditorService reaches for LevelDirectory. The source lookup is what additionally
            // covers a workshop level, which does have a folder and still may not be edited.
            if (info.LevelDirectory == null) return false;

            var sourceId = _levelsCache.SourceOf(info);
            if (sourceId == null) return true;

            foreach (var source in _levelsExplorer.Sources)
                if (source.Id == sourceId)
                    return source.IsWritable;

            return true;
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
        }

        private void RefreshBrowser()
            => _browser.Refresh(_levelsCache.List, _levelsCache.SourceOf);

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            var sources = _levelsExplorer.Sources;
            var ids = new List<string>(sources.Count);
            foreach (var source in sources) ids.Add(source.Id);
            _browser.Register(ids).AddTo(_disposables);

            _browser.RefreshRequested += RefreshBrowser;
            _browser.Chosen.Subscribe(info => _loadLevelRunner.CallAsync(info)).AddTo(_disposables);
            _orientation.PortraitChanged.Subscribe(_browser.SetPortrait).AddTo(_disposables);

            // The browser has no button to grey out - a level is opened by choosing a ROW - so the
            // whole browser is what follows the busy slot. `EditorService.LoadLevelAsync` already
            // refuses while something else is writing, but a refusal the author cannot see reads as
            // a browser that stopped working.
            _busy.Changed.Subscribe(busy => Root.SetEnabled(!busy)).AddTo(_disposables);
            Root.SetEnabled(!_busy.IsBusy);

            _levelsCache.EntriesUpdated.Subscribe(_ => LevelsCacheOnEntriesUpdated()).AddTo(_disposables);

            _levelsExplorerFetchRunner.AddTo(_disposables);
            _loadLevelRunner.AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();

            _browser.RefreshRequested -= RefreshBrowser;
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

            _browser.SetPortrait(_orientation.IsPortrait);
            _levelsExplorerFetchRunner.CallAsync();
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _loadingImageView.Hide();
            _levelsExplorerFetchRunner.Cancel();
            _levelsCache.Clear(_gameData.MetaInfo);
        }
    }
}