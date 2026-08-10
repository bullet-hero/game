using System;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.Shared.Primitives;
using SimpleUITK;
using UniRx;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Views
{
    public class LevelSettingsView : ViewParent
    {
        private readonly EditorService _editor;
        private readonly KeybindingsService _keybindings;
        private readonly ScopeManager _scopeManager;
        private readonly FileSystemService _fileSystem;

        private readonly Button _close;
        private readonly Button _quit;
        private readonly Button _save;
        private readonly Button _openSaveFolder;
        private readonly ButtonMaskGroupWrapper _buttonGroupWrapper;

        private readonly GeneratorsView _generatorsView;

        private readonly EditorLevelView _levelView;
        private readonly LevelCoreView _coreView;
        private readonly LevelMetadataView _metadataView;
        private readonly ResourceMetaEditorView _resourceMetaEditorView;
        private readonly LevelTexturesView _texturesView;
        private readonly LevelFontsView _fontsView;
        private readonly LevelAudiosView _audiosView;
        private readonly LevelCollidersView _collidersView;
        private readonly CompositeColliderEditorView _colliderEditorView;
        private readonly ColliderLibraryBrowserView _colliderLibraryBrowserView;
        private readonly LevelThemesView _themesView;
        private readonly ThemeEditorView _themeEditorView;
        private readonly ThemeLibraryBrowserView _themeLibraryBrowserView;
        private readonly LevelEffectsView _effectsView;
        private readonly EffectEditorView _effectEditorView;
        private readonly EffectLibraryBrowserView _effectLibraryBrowserView;
        private readonly LevelPrefabsView _prefabsView;
        private readonly PrefabLibraryBrowserView _prefabLibraryBrowserView;
        private readonly LevelRulesView _rulesView;
        private readonly LevelFontCacheView _fontCacheView;
        private readonly LevelDangerousView _dangerousView;

        private readonly CompositeDisposable _disposables;

        public LevelSettingsView(EditorLevelView levelView, LevelCoreView coreView, LevelMetadataView metadataView,
            ResourceMetaEditorView resourceMetaEditorView, LevelTexturesView texturesView,
            LevelFontsView fontsView, LevelAudiosView audiosView, LevelCollidersView collidersView,
            CompositeColliderEditorView colliderEditorView, ColliderLibraryBrowserView colliderLibraryBrowserView,
            LevelThemesView themesView,
            ThemeEditorView themeEditorView, ThemeLibraryBrowserView themeLibraryBrowserView,
            LevelEffectsView effectsView, EffectEditorView effectEditorView, EffectLibraryBrowserView effectLibraryBrowserView,
            LevelPrefabsView prefabsView, PrefabLibraryBrowserView prefabLibraryBrowserView,
            LevelRulesView rulesView, LevelFontCacheView fontCacheView, LevelDangerousView dangerousView,
            GeneratorsView generatorsView,
            EditorService editor, KeybindingsService keybindings, FileSystemService fileSystem,
            ScopeManager scopeManager, VisualElement root) : base(root)
        {
            _editor = editor;
            _keybindings = keybindings;
            _scopeManager = scopeManager;
            _fileSystem = fileSystem;
            _close = Root.Q<Button>("close");
            _quit = Root.Q<Button>("quit");
            _save = Root.Q<Button>("save");
            _openSaveFolder = Root.Q<Button>("open-save-folder");

            _generatorsView = generatorsView;
            _levelView = levelView;
            _coreView = coreView;
            _metadataView = metadataView;
            _resourceMetaEditorView = resourceMetaEditorView;
            _texturesView = texturesView;
            _fontsView = fontsView;
            _audiosView = audiosView;
            _collidersView = collidersView;
            _colliderEditorView = colliderEditorView;
            _colliderLibraryBrowserView = colliderLibraryBrowserView;
            _themesView = themesView;
            _themeEditorView = themeEditorView;
            _themeLibraryBrowserView = themeLibraryBrowserView;
            _effectsView = effectsView;
            _effectEditorView = effectEditorView;
            _effectLibraryBrowserView = effectLibraryBrowserView;
            _prefabsView = prefabsView;
            _prefabLibraryBrowserView = prefabLibraryBrowserView;
            _rulesView = rulesView;
            _fontCacheView = fontCacheView;
            _dangerousView = dangerousView;

            AddChild(_levelView);
            AddChild(_coreView);
            AddChild(_metadataView);
            // Opened from the Metadata tab, never by the tab button group - same treatment as the
            // library browser modals below.
            AddChild(_resourceMetaEditorView);
            AddChild(_texturesView);
            AddChild(_fontsView);
            AddChild(_audiosView);
            AddChild(_collidersView);
            AddChild(_colliderEditorView);
            AddChild(_colliderLibraryBrowserView);
            AddChild(_themesView);
            AddChild(_themeEditorView);
            AddChild(_themeLibraryBrowserView);
            AddChild(_effectsView);
            AddChild(_effectEditorView);
            AddChild(_effectLibraryBrowserView);
            AddChild(_prefabsView);
            AddChild(_prefabLibraryBrowserView);
            AddChild(_rulesView);
            AddChild(_fontCacheView);
            AddChild(_dangerousView);
            
            var mask = new BitMask64(false, true);
            mask.Set(0, true);
            _buttonGroupWrapper = new ButtonMaskGroupWrapper(mask);
            
            _disposables = new CompositeDisposable(8);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _close.SubscribeCallback<ClickEvent>(Close).AddTo(_disposables);
            _quit.SubscribeCallback<ClickEvent>(Quit).AddTo(_disposables);
            _save.SubscribeCallback<ClickEvent>(OnSaveClicked).AddTo(_disposables);
            _openSaveFolder.SubscribeCallback<ClickEvent>(OnOpenSaveFolderClicked).AddTo(_disposables);
            
            _buttonGroupWrapper.Add(Root, "play", _levelView);
            _buttonGroupWrapper.Add(Root, "core", _coreView);
            _buttonGroupWrapper.Add(Root, "metadata", _metadataView);
            _buttonGroupWrapper.Add(Root, "textures", _texturesView);
            _buttonGroupWrapper.Add(Root, "fonts", _fontsView);
            _buttonGroupWrapper.Add(Root, "audios", _audiosView);
            _buttonGroupWrapper.Add(Root, "colliders", _collidersView);
            _buttonGroupWrapper.Add(Root, "themes", _themesView);
            _buttonGroupWrapper.Add(Root, "effects", _effectsView);
            _buttonGroupWrapper.Add(Root, "prefabs", _prefabsView);
            _buttonGroupWrapper.Add(Root, "rules", _rulesView);
            _buttonGroupWrapper.Add(Root, "fontcache", _fontCacheView);
            _buttonGroupWrapper.Add(Root, "dangerous-zone", _dangerousView);
            _buttonGroupWrapper.AddTo(_disposables);

            _coreView.OpenGeneratorRequested.Subscribe(OnOpenGeneratorRequested).AddTo(_disposables);
        }

        // The generators modal lives inside EditorView, which this screen covers completely, so it
        // would open underneath and look like nothing happened - this screen closes first. Its own
        // state survives: reopening Level Settings lands back on the same tab.
        private void OnOpenGeneratorRequested(string nameKey)
        {
            Hide();
            _generatorsView.Open(nameKey);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        private IDisposable _cancelDisposable;
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancel(Close);
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
        }

        private void Close(InputAction.CallbackContext ctx)
        {
            Hide();
        }
        private void Close(ClickEvent evt)
        {
            Hide();
        }
        private async void Quit(ClickEvent evt)
        {
            await _editor.Save();
            _scopeManager.Load("Menu");
        }
        // Saving without leaving: Quit below saves too, but an author who just filled in a page of
        // metadata wants it on disk before continuing, not after closing the screen.
        private async void OnSaveClicked(ClickEvent evt)
        {
            await _editor.Save();
        }
        private void OnOpenSaveFolderClicked(ClickEvent evt)
        {
            _fileSystem.OpenFolder(PathUtils.GetSaveRootDirectoryInfo().FullName);
        }
    }
}