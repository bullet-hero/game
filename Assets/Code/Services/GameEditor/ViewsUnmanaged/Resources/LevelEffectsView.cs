using BH.Services.GameEditor.Utils;
using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Lists the current level's Effects (Level.Resources.Effects). Same shape as
    /// LevelThemesView - no file/URI/browse/reimport concept, effects are pure in-editor-authored
    /// data - so this is a standalone View; Add creates a fresh default resource then opens
    /// EffectEditorView bound to it, Edit (clicking a row) opens the same editor bound to that
    /// row's existing id, Remove goes straight through LevelEffectsService.
    /// </summary>
    public class LevelEffectsView : View
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly LevelEffectsService _effectsService;
        private readonly EffectEditorView _editor;
        private readonly EffectLibraryBrowserView _libraryBrowser;
        private readonly UserLogger _logger;
        private readonly BusyGateService _busy;

        private readonly ListView _list;
        private readonly Button _add;
        private readonly Button _import;

        // Level.Resources.Effects is a Dictionary<EffectId,EffectData> (unordered, not IList) -
        // ListView needs an IList itemsSource, so this is a rebuilt-on-Refresh snapshot, same
        // role as LevelThemesView's own _themes snapshot.
        private readonly List<EffectData> _effects = new();

        private readonly CompositeDisposable _disposables = new(8);

        private readonly EditorSettings _editorSettings;

        private readonly ResourceDeleteConfirmView _deleteConfirm;

        public LevelEffectsView(GameData gameData, LevelEditor levelEditor, LevelEffectsService effectsService,
            EffectEditorView editor, EffectLibraryBrowserView libraryBrowser, EditorSettings editorSettings,
            UserLogger logger, BusyGateService busy, ResourceDeleteConfirmView deleteConfirm,
            VisualElement root) : base(root)
        {
            _deleteConfirm = deleteConfirm;
            _busy = busy;
            _gameData = gameData;
            _levelEditor = levelEditor;
            _effectsService = effectsService;
            _editor = editor;
            _libraryBrowser = libraryBrowser;
            _editorSettings = editorSettings;
            _logger = logger;

            _list = Root.Q<ListView>("resources-effects-list");
            _add = Root.Q<Button>("resources-effects-add");
            _import = Root.Q<Button>("resources-effects-import");

            _list.itemsSource = _effects;
            _list.makeItem = MakeItem;
            _list.bindItem = BindItem;
            _list.selectionType = SelectionType.None;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _add.SubscribeCallback<ClickEvent>(OnAddClicked).AddTo(_disposables);
            _import.SubscribeCallback<ClickEvent>(OnImportClicked).AddTo(_disposables);
            // EffectEditorView's Save (OpLevelUpdateEffectResource) fires this like any other
            // operation - refresh so a renamed effect's row updates immediately instead of only on
            // the next ShowImpl (switching tabs away from and back to this one).
            var refreshGate = new HiddenRefreshGate(Root, Refresh).AddTo(_disposables);
            _levelEditor.AnyApplied.Subscribe(_ => refreshGate.Request()).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void ShowImpl()
        {
            base.ShowImpl();
            Refresh();
        }

        private void Refresh()
        {
            _effects.Clear();
            if (_gameData.ValidLevel)
                _effects.AddRange(_gameData.Level.Resources.Effects.Values);

            _list.RefreshItems();
        }

        // Same "wire once in MakeItem, repoint via ItemState in BindItem" pattern as
        // LevelThemesView - avoids stacking click handlers on pooled/reused rows. The row itself
        // is the "open editor" button; remove stops propagation so it doesn't also open it.
        private VisualElement MakeItem()
        {
            var element = _editorSettings.Templates.LevelEffectItem.Instantiate();
            var state = new ItemState();
            element.userData = state;
            element.RegisterCallback<ClickEvent>(_ => state.OnEdit?.Invoke());
            element.Q<Button>("export").RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                state.OnExport?.Invoke();
            });
            element.Q<Button>("remove").RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                state.OnRemove?.Invoke();
            });
            return element;
        }
        private sealed class ItemState
        {
            public Action OnEdit;
            public Action OnExport;
            public Action OnRemove;
        }
        private void BindItem(VisualElement element, int index)
        {
            var effectData = _effects[index];
            var name = string.IsNullOrEmpty(effectData.Name) ? "(unnamed)" : effectData.Name;
            element.Q<Label>("name").text = $"{name} ({effectData.EffectId.value})";

            var state = (ItemState)element.userData;
            state.OnEdit = () => _editor.Open(effectData.EffectId);
            state.OnExport = () => ExportEffect(effectData.EffectId);
            // ASKED ONLY WHEN SOMETHING STILL POINTS AT IT - a resource nothing references is
            // deleted straight through, since a confirmation that always appears is one an
            // author learns to dismiss without reading. ResourceDeleteConfirmView's own header
            // carries why this is not the app-wide DangerousActionView.
            state.OnRemove = () =>
            {
                var references = ResourceReferenceUtils.CountEffectReferences(_gameData.Level, effectData.EffectId);
                if (references <= 0)
                {
                    _effectsService.RemoveEffect(effectData.EffectId);
                    Refresh();
                    return;
                }

                _deleteConfirm.Ask(references, () =>
                {
                    _effectsService.RemoveEffect(effectData.EffectId);
                    Refresh();
                });
            };
        }

        private void OnAddClicked(ClickEvent evt)
        {
            var effectId = _effectsService.AddEffect(LevelEffectsService.DefaultName);
            Refresh();
            _editor.Open(effectId);
        }
        private void OnImportClicked(ClickEvent evt) => _libraryBrowser.Open(Refresh);

        // ONE EXPORT AT A TIME. The library service refuses to overwrite by testing for the
        // file BEFORE writing it, so two presses both pass that test while the first write is
        // still in flight - two concurrent writes to one path, and the entry added to the
        // library list twice. The row button is pooled and rebound, so the busy slot is the
        // whole guard here; there is no fixed button to grey.
        private async void ExportEffect(EffectId effectId)
        {
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            try
            {
                await _effectsService.ExportToLibrary(effectId);
                _logger.InfoKey("editor_effects_exported-library");
            }
            catch (InvalidOperationException e)
            {
                _logger.Error(e.Message);
            }
        }
    }
}
