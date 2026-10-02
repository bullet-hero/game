using BH.Services.Shared.Storage;
using System;
using System.IO;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.GamePlayer.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.GameEditor.ViewsUnmanaged.Raw;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Services.Shared.UI;
using BH.Shared.Async;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using BH.Shared.Logging;
using BH.Shared.Primitives;
using SimpleUITK;
using UniRx;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Views
{
    public class LevelSettingsView : ViewParent
    {
        private readonly LevelCollectionsView _collectionsView;
        private readonly LevelPublicationView _publicationView;
        private readonly EditorService _editor;
        private readonly UnsavedChangesGuard _unsavedChanges;
        private readonly KeybindingsService _keybindings;
        private readonly ScopeManager _scopeManager;
        private readonly EditorReadOnlyService _readOnly;
        private readonly FileSystemService _fileSystem;
        private readonly GameData _gameData;

        private readonly Button _close;
        private readonly Button _quit;
        private readonly Button _save;
        private readonly Button _openLevelFolder;
        private readonly Button _exportVideo;
        private readonly VideoExportView _videoExportView;
        private readonly ILocalizedText _loc;
        private readonly ButtonMaskGroupWrapper _buttonGroupWrapper;
        private readonly BusyButtonView _saveBusy;
        private readonly BusyButtonView _quitBusy;

        private readonly GeneratorsView _generatorsView;

        private readonly EditorLevelView _levelView;
        private readonly LevelCoreView _coreView;
        private readonly LevelMetadataView _metadataView;
        private readonly ResourceMetaEditorView _resourceMetaEditorView;
        private readonly LevelTexturesView _texturesView;
        private readonly LevelFontsView _fontsView;
        private readonly LevelAudiosView _audiosView;
        private readonly LevelShapesView _shapesView;
        private readonly ShapeEditorView _shapeEditorView;
        private readonly ShapeLibraryBrowserView _shapeLibraryBrowserView;
        private readonly LevelThemesView _themesView;
        private readonly ThemeEditorView _themeEditorView;
        private readonly ThemeLibraryBrowserView _themeLibraryBrowserView;
        private readonly LevelEffectsView _effectsView;
        private readonly EffectEditorView _effectEditorView;
        private readonly EffectLibraryBrowserView _effectLibraryBrowserView;
        private readonly LevelPrefabsView _prefabsView;
        private readonly PrefabLibraryBrowserView _prefabLibraryBrowserView;
        private readonly LevelHistoryView _historyView;
        private readonly LevelRulesView _rulesView;
        private readonly LevelFontCacheView _fontCacheView;
        private readonly RawView _rawView;
        private readonly RawAddView _rawAddView;
        private readonly LevelDangerousView _dangerousView;
        private readonly LevelBackupsView _backupsView;
        private readonly ResourceDeleteConfirmView _resourceDeleteView;

        // THE FOUR DEVICE-WIDE LIBRARIES, refreshed when this screen comes up. Each browser modal
        // already fetches on its own Show, which is what made the miss invisible: the list was
        // current the moment it was opened and stale everywhere else, so a shape saved from another
        // level - or a file dropped into `resources/` between two sessions of this screen - was
        // absent from every count and every picker until the browser itself was opened once.
        //
        // ONE RUNNER PER SERVICE rather than one for all four: a Fetch clears its own list and
        // appends to it across awaits, so two overlapping runs against the same service interleave
        // into duplicates. A runner cancels the run it already has before starting another, which is
        // exactly the guard that needs to be per-service.
        private readonly AsyncRunner _shapeLibraryFetch;
        private readonly AsyncRunner _themeLibraryFetch;
        private readonly AsyncRunner _effectLibraryFetch;
        private readonly AsyncRunner _prefabLibraryFetch;

        private readonly CompositeDisposable _disposables;

        // The tab names, as the UXML spells them, so a caller sending the author to one does not have
        // to know this screen's registration order. Used by the search palette: choosing a resource
        // out of it opens the screen ON the tab that resource lives on.
        public const string TabTextures = "textures";
        public const string TabFonts = "fonts";
        public const string TabAudios = "audios";
        public const string TabShapes = "shapes";
        public const string TabThemes = "themes";
        public const string TabEffects = "effects";
        public const string TabPrefabs = "prefabs";

        public LevelSettingsView(LevelCollectionsView collectionsView, LevelPublicationView publicationView,
            EditorLevelView levelView, LevelCoreView coreView, LevelMetadataView metadataView,
            ResourceMetaEditorView resourceMetaEditorView, LevelTexturesView texturesView,
            LevelFontsView fontsView, LevelAudiosView audiosView, LevelShapesView shapesView,
            ShapeEditorView shapeEditorView, ShapeLibraryBrowserView shapeLibraryBrowserView,
            LevelThemesView themesView,
            ThemeEditorView themeEditorView, ThemeLibraryBrowserView themeLibraryBrowserView,
            LevelEffectsView effectsView, EffectEditorView effectEditorView,
            EffectLibraryBrowserView effectLibraryBrowserView,
            LevelPrefabsView prefabsView, PrefabLibraryBrowserView prefabLibraryBrowserView,
            LevelHistoryView historyView, LevelRulesView rulesView, LevelFontCacheView fontCacheView,
            RawView rawView, RawAddView rawAddView, LevelDangerousView dangerousView,
            LevelBackupsView backupsView, ResourceDeleteConfirmView resourceDeleteView,
            LevelResourceConflictView resourceConflictView,
            GeneratorsView generatorsView, VideoExportView videoExportView, ILocalizedText loc,
            EditorService editor, UnsavedChangesGuard unsavedChanges,
            KeybindingsService keybindings, FileSystemService fileSystem,
            ScopeManager scopeManager, GameData gameData, BusyGateService busy,
            EditorReadOnlyService readOnly,
            ShapeLibraryService shapeLibrary, ThemeLibraryService themeLibrary,
            EffectLibraryService effectLibrary, PrefabLibraryService prefabLibrary,
            VisualElement root) : base(root)
        {
            _editor = editor;
            _unsavedChanges = unsavedChanges;
            _keybindings = keybindings;
            _scopeManager = scopeManager;
            _readOnly = readOnly;
            _fileSystem = fileSystem;
            _gameData = gameData;
            _close = Root.Q<Button>("close");
            _quit = Root.Q<Button>("quit");
            _save = Root.Q<Button>("save");
            _openLevelFolder = Root.Q<Button>("open-level-folder");
            _exportVideo = Root.Q<Button>("export-video");
            _videoExportView = videoExportView;
            _loc = loc;

            _generatorsView = generatorsView;
            _levelView = levelView;
            _coreView = coreView;
            _metadataView = metadataView;
            _resourceMetaEditorView = resourceMetaEditorView;
            _texturesView = texturesView;
            _fontsView = fontsView;
            _audiosView = audiosView;
            _shapesView = shapesView;
            _shapeEditorView = shapeEditorView;
            _shapeLibraryBrowserView = shapeLibraryBrowserView;
            _themesView = themesView;
            _themeEditorView = themeEditorView;
            _themeLibraryBrowserView = themeLibraryBrowserView;
            _effectsView = effectsView;
            _effectEditorView = effectEditorView;
            _effectLibraryBrowserView = effectLibraryBrowserView;
            _prefabsView = prefabsView;
            _prefabLibraryBrowserView = prefabLibraryBrowserView;
            _historyView = historyView;
            _rulesView = rulesView;
            _fontCacheView = fontCacheView;
            _rawView = rawView;
            _rawAddView = rawAddView;
            _dangerousView = dangerousView;
            _backupsView = backupsView;
            _resourceDeleteView = resourceDeleteView;

            _shapeLibraryFetch = new AsyncRunner(shapeLibrary.Fetch);
            _themeLibraryFetch = new AsyncRunner(themeLibrary.Fetch);
            _effectLibraryFetch = new AsyncRunner(effectLibrary.Fetch);
            _prefabLibraryFetch = new AsyncRunner(prefabLibrary.Fetch);

            AddChild(_levelView);
            AddChild(_coreView);
            // Asked by an import from any resource tab or library browser on this screen.
            AddChild(resourceConflictView);
            AddChild(_metadataView);
            // Opened from the Metadata tab, never by the tab button group - same treatment as the
            // library browser modals below.
            AddChild(_resourceMetaEditorView);
            AddChild(_texturesView);
            AddChild(_fontsView);
            AddChild(_audiosView);
            AddChild(_shapesView);
            AddChild(_shapeEditorView);
            AddChild(_shapeLibraryBrowserView);
            AddChild(_themesView);
            AddChild(_themeEditorView);
            AddChild(_themeLibraryBrowserView);
            AddChild(_effectsView);
            AddChild(_effectEditorView);
            AddChild(_effectLibraryBrowserView);
            AddChild(_prefabsView);
            _collectionsView = collectionsView;
            _publicationView = publicationView;
            AddChild(_collectionsView);
            AddChild(_publicationView);
            AddChild(_prefabLibraryBrowserView);
            AddChild(_historyView);
            AddChild(_rulesView);
            AddChild(_fontCacheView);
            AddChild(_rawView);
            // Opened from the Raw tab's + buttons, never by the tab button group - same treatment as
            // the library browser modals above.
            AddChild(_rawAddView);
            AddChild(_dangerousView);
            // Opened from the Dangerous Zone tab, never by the tab button group - same treatment as
            // the library browser modals above.
            AddChild(_backupsView);
            // Opened by whichever resource tab is about to delete something still referenced -
            // never by the tab button group, and adopted here because every one of those tabs
            // is a child of this view rather than a ViewParent of its own.
            AddChild(_resourceDeleteView);

            var mask = new BitMask64(false, true);
            mask.Set(0, true);
            _buttonGroupWrapper = new ButtonMaskGroupWrapper(mask);

            // Both write, and this screen is a SIBLING of the editor screen rather than a child of it -
            // so the editor's own "disable everything" pass does not reach either button, and each one
            // has to carry the slot itself.
            _saveBusy = new BusyButtonView(busy, _save);
            _quitBusy = new BusyButtonView(busy, _quit);

            _disposables = new CompositeDisposable(8);
        }

        /// <summary>
        /// Shows this screen with <paramref name="tabName"/> open. Already-open tabs stay open - the
        /// tab group is a mask, not a radio group, so this adds one rather than replacing the set.
        /// </summary>
        public void ShowWithTab(string tabName)
        {
            Show();
            if (!string.IsNullOrEmpty(tabName)) _buttonGroupWrapper.Open(Root, tabName);
        }

        /// <summary> Shows this screen on its Play tab with <paramref name="options"/> in the controls -
        /// where Back to Options from a run launched from the editor lands. </summary>
        public void ShowPlayTab(LevelPlayerInfo options)
        {
            _levelView.Apply(options);
            ShowWithTab("play");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _close.SubscribeCallback<ClickEvent>(Close).AddTo(_disposables);
            _quit.SubscribeCallback<ClickEvent>(Quit).AddTo(_disposables);
            _save.SubscribeCallback<ClickEvent>(OnSaveClicked).AddTo(_disposables);

            _saveBusy.Register().AddTo(_disposables);
            _quitBusy.Register().AddTo(_disposables);
            _openLevelFolder.SubscribeCallback<ClickEvent>(OnOpenLevelFolderClicked).AddTo(_disposables);
            _exportVideo.SubscribeCallback<ClickEvent>(_ => OnExportVideoClicked()).AddTo(_disposables);
            _exportVideo.text = _loc.Get(ExportVideoKey);
            _loc.LanguageChanged.Subscribe(_ => _exportVideo.text = _loc.Get(ExportVideoKey)).AddTo(_disposables);

            // There is no Storage Access Framework equivalent of "show me this folder", so on
            // Android this one is off - the same answer `EditorSettingsView` already gives its own
            // Open Game Folder button through `PathUtils.CanOpenFolder`.
            PushOpenLevelFolderEnabled();

            _buttonGroupWrapper.Add(Root, "play", _levelView);
            _buttonGroupWrapper.Add(Root, "core", _coreView);
            _buttonGroupWrapper.Add(Root, "metadata", _metadataView);

            // NO VIEW CLASS: the Publication tab is a placeholder saying the feature is not built
            // yet, so it is bound to its element by name - the same by-name overload the editor
            // settings screen's static panels use. It gets one when there is something to publish.
            _buttonGroupWrapper.Add(Root, "publication", _publicationView);
            _buttonGroupWrapper.Add(Root, "textures", _texturesView);
            _buttonGroupWrapper.Add(Root, "fonts", _fontsView);
            _buttonGroupWrapper.Add(Root, "audios", _audiosView);
            _buttonGroupWrapper.Add(Root, "shapes", _shapesView);
            _buttonGroupWrapper.Add(Root, "themes", _themesView);
            _buttonGroupWrapper.Add(Root, "effects", _effectsView);
            _buttonGroupWrapper.Add(Root, "prefabs", _prefabsView);
            _buttonGroupWrapper.Add(Root, "collections", _collectionsView);
            _buttonGroupWrapper.Add(Root, "history", _historyView);
            _buttonGroupWrapper.Add(Root, "rules", _rulesView);
            _buttonGroupWrapper.Add(Root, "fontcache", _fontCacheView);
            _buttonGroupWrapper.Add(Root, "raw", _rawView);
            _buttonGroupWrapper.Add(Root, "dangerous-zone", _dangerousView);
            _buttonGroupWrapper.AddTo(_disposables);

            _readOnly.Changed.Subscribe(ApplyReadOnly).AddTo(_disposables);
            ApplyReadOnly(_readOnly.IsReadOnly);

            _coreView.OpenGeneratorRequested.Subscribe(OnOpenGeneratorRequested).AddTo(_disposables);
            _prefabsView.EditRequested.Subscribe(OnEditPrefabRequested).AddTo(_disposables);
        }

        // THE ONE ELEMENT THAT HAS TO GO GREY IS `buttons`, and it is one element because everything
        // that writes from this screen is inside it: every tab button, Save, Open Level Folder, Raw
        // and Dangerous Zone. `bottom-container` is deliberately left alone - Close has to keep
        // working, and Save/Quit down there already grey themselves off the busy slot a jump holds.
        //
        // The open tab's own content is NOT disabled: the History tab is the one the author is
        // looking at while a jump runs, and its Cancel button is the way out of it.
        private void ApplyReadOnly(bool readOnly)
        {
            Root.Q<VisualElement>("buttons")?.Q<ScrollView>()?.SetEnabled(!readOnly);
        }

        // The generators modal lives inside EditorView, which this screen covers completely, so it
        // would open underneath and look like nothing happened - this screen closes first. Its own
        // state survives: reopening Level Settings lands back on the same tab.
        private void OnOpenGeneratorRequested(string nameKey)
        {
            Hide();
            _generatorsView.Open(nameKey);
        }

        // Prefab Mode is already open by the time this arrives (LevelPrefabsView entered it) - all
        // that is left is to uncover the editor, whose Prefab timeline/inspector tabs are what the
        // author actually came for. Same reason as the generators modal above.
        private void OnEditPrefabRequested(Unit _)
        {
            Hide();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();

            _shapeLibraryFetch.Dispose();
            _themeLibraryFetch.Dispose();
            _effectLibraryFetch.Dispose();
            _prefabLibraryFetch.Dispose();
        }

        private IDisposable _cancelDisposable;

        // 571 authored elements plus everything the resource lists and the history tab build at
        // runtime, closed for most of a session - see Docs/Plans/UI_PANEL_COST_PLAN.md. LevelHistoryView
        // lives in here and keeps a `RefreshTimes` scheduled item: while this screen is detached that
        // item stops, and it resumes when the screen comes back, which is the whole of what it does.
        protected override bool DetachWhenHidden => true;

        // One of EditorRoot.uxml's three base screens, and the modals beside them are only above them
        // while this holds - see ViewStackOrder.
        protected override ViewStackOrder StackOrderOnShow => ViewStackOrder.Back;

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Close);

            RefreshLibraries();

            // Pushed on every open rather than once at build: this screen outlives the level it
            // describes, and whether that level has a folder at all is the level's answer.
            PushOpenLevelFolderEnabled();
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();

            // Cancelled rather than left running: the screen is DETACHED when hidden
            // (DetachWhenHidden), so a fetch still walking the disk is filling lists nothing is
            // showing, and the next Show starts a fresh one anyway.
            CancelLibraryFetches();
        }

        // Fire and forget, like every other fetch of these four: a library that cannot be read logs
        // its own line and leaves the list as it was, and the screen has nothing useful to do about
        // it either way. Not gated on the busy slot - these read `resources/`, never the level's own
        // folder, which is the same reasoning AutosaveService's header spells out for backups.
        private void RefreshLibraries()
        {
            _shapeLibraryFetch.CallAsync();
            _themeLibraryFetch.CallAsync();
            _effectLibraryFetch.CallAsync();
            _prefabLibraryFetch.CallAsync();
        }

        private void CancelLibraryFetches()
        {
            _shapeLibraryFetch.Cancel();
            _themeLibraryFetch.Cancel();
            _effectLibraryFetch.Cancel();
            _prefabLibraryFetch.Cancel();
        }

        private void Close()
        {
            Hide();
        }

        private void Close(ClickEvent evt)
        {
            Hide();
        }

        // QUIT USED TO SAVE SILENTLY. Leaving for the menu is not a save, and an author who meant to
        // walk away from an experiment had it written to disk for them; the same press with the
        // opposite intent had no way to say so. It asks now, with all three answers - unlike Play,
        // Discard here really does throw the edits away and nothing re-reads them later.
        private async void Quit(ClickEvent evt)
        {
            if (!await _unsavedChanges.ConfirmReplaceAsync(default)) return;

            _scopeManager.Load("Menu");
        }

        // Saving without leaving: Quit below saves too, but an author who just filled in a page of
        // metadata wants it on disk before continuing, not after closing the screen.
        private async void OnSaveClicked(ClickEvent evt)
        {
            await _editor.Save();
        }

        // A LEVEL NEED NOT HAVE A FOLDER, and that is legal data rather than an error state: a
        // level the game ships is read through URIs and carries a NULL LevelDirectory (Core's
        // LevelMetaInfo spells the contract out). The two lines this replaced threw on exactly that
        // - AssertMeta raises a NullReferenceException of its own, and `.FullName` on a null
        // directory raises the real one - and a throw inside a ClickEvent callback is swallowed by
        // UI Toolkit into "the button does nothing", which is the one failure mode a convenience
        // button must not have. The answer is the same one PathUtils.OpenFolder already gives for a
        // folder that is not there: one log line and nothing else.

        /// <summary> The open level's own folder, or null when it has none. </summary>
        private DirectoryInfo LevelFolder =>
            _gameData.MetaInfo.IsValid() ? _gameData.MetaInfo.LevelDirectory : null;

        private void PushOpenLevelFolderEnabled()
        {
            _openLevelFolder.SetEnabled(_fileSystem.CanRevealFolder && LevelFolder is { Exists: true });

            // Desktop only, like the folder button above: the export writes through raw file paths.
            _exportVideo.style.display = _fileSystem.CanUseRawPaths ? DisplayStyle.Flex : DisplayStyle.None;
            _exportVideo.SetEnabled(_videoExportView.CanOpen);
        }

        private const string ExportVideoKey = "editor_video-export_open";

        // Same reason as the generators modal below: the export window lives inside EditorView, which
        // this screen covers completely, so this screen closes first.
        private void OnExportVideoClicked()
        {
            if (!_videoExportView.CanOpen) return;
            Hide();
            _videoExportView.Open();
        }

        // The level's OWN folder, not the save root: this screen is scoped to one level, and its
        // resources (images, audio) sit next to level.json rather than anywhere above it - the save
        // root is one click up from here and is what Settings' "Open Game Folder" answers instead.
        private void OnOpenLevelFolderClicked(ClickEvent evt)
        {
            var directory = LevelFolder;
            if (directory is not { Exists: true })
            {
                BHLogger.LogWarning<LevelSettingsView>("This level has no folder on disk to open.");
                return;
            }

            _fileSystem.OpenFolder(directory.FullName);
        }
    }
}