using BH.Core;
using System;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Shared.Localization;
using BH.Services.GameEditor.InspectorEffect.Groups;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Modal editor for a single Effect resource's full field set - "local working copy, one
    /// atomic op on Save" (same philosophy as ThemeEditorView/ShapeEditorView), unlike
    /// the docked Inspector's "Effect" tab (InspectorEffectView), which still edits the same
    /// InspectorEffectConfig/Core/Forces/Shape/Angle/Scale/ColorView group classes live,
    /// field-by-field. Open() clones the current EffectData into a private draft and rebinds every
    /// group view to it via their deferred-mode Bind(effectId, draft) overload - see each group
    /// view's own ExecuteOrApply/TryGetEffectData for how that redirects field edits away from
    /// _editor.Execute and onto the draft in place. Save hands the finished draft to
    /// LevelEffectsService.UpdateEffect (one OpLevelUpdateEffectResource, one undo step); Cancel/
    /// Close/losing focus just discards it - nothing here ever touches the level until Save.
    /// Open() only ever binds an EffectId that already exists in Level.Resources.Effects -
    /// LevelEffectsView creates the resource via LevelEffectsService.AddEffect first, then opens
    /// this already bound to the new id.
    /// </summary>
    public class EffectEditorView : View
    {
        private readonly GameData _gameData;
        private readonly LevelEffectsService _effectsService;

        private readonly Label _effectIdLabel;
        private readonly TextField _nameField;
        private readonly Button _save;
        private readonly Button _cancel;
        private readonly Button _close;
        private readonly Button _regenerateId;

        private readonly InspectorEffectConfigView _configView;
        private readonly InspectorEffectCoreView _coreView;
        private readonly InspectorEffectForcesView _forcesView;
        private readonly InspectorEffectShapeView _shapeView;
        private readonly InspectorEffectAngleView _angleView;
        private readonly InspectorEffectScaleView _scaleView;
        private readonly InspectorEffectColorView _colorView;

        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(6);
        private EffectId _effectId = EffectId.Null;
        private EffectData _draft;
        private readonly EffectId[] _draftIds = new EffectId[1];
        private bool IsBound => _effectId != EffectId.Null;

        private readonly ILocalizedText _loc;

        // THE LIBRARY'S WAY IN. An effect that lives in the personal library or a collection has no
        // level operation to go through, so Save hands the draft to whoever opened it instead, and the
        // level is never touched - the group views already write only to the draft in this mode. Read
        // only (a Workshop collection) greys Save.
        private Action<EffectData> _detachedSave;
        private bool _readOnly;

        public EffectEditorView(GameData gameData, LevelEditor editor, OperationPool operationPool,
            EditorSettings settings,
            LevelEffectsService effectsService, RegistryManager registryManager, GameResources gameResources,
            SearchPickerView picker, ReferenceNameService names,
            CurveEditorView curveEditor, GradientEditorView gradientEditor, ThemeRefSelectorView themeRefSelector,
            VisualElement root,
            ILocalizedText loc, LocalizedBinder binder, KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _loc = loc;
            _gameData = gameData;
            _effectsService = effectsService;

            _effectIdLabel = Root.Q<Label>("effect-editor-effect-id");
            _nameField = Root.Q<TextField>("effect-editor-name");
            _nameField.isDelayed = true;
            _save = Root.Q<Button>("save");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");
            _regenerateId = Root.Q<Button>("effect-editor-regenerate-id");

            _configView = new InspectorEffectConfigView(root, settings, editor, operationPool, gameData);
            _coreView = new InspectorEffectCoreView(root, settings, registryManager, picker, names,
                editor, operationPool, gameData, gameResources, _loc);
            _forcesView = new InspectorEffectForcesView(root, settings, editor, operationPool, gameData, _loc);
            _shapeView = new InspectorEffectShapeView(root, settings, editor, operationPool, gameData, loc, binder);
            _angleView = new InspectorEffectAngleView(root, settings, editor, operationPool, gameData, curveEditor, loc,
                binder);
            _scaleView = new InspectorEffectScaleView(root, settings, editor, operationPool, gameData, curveEditor, loc,
                binder);
            _colorView = new InspectorEffectColorView(root, settings, editor, operationPool, gameData, gradientEditor,
                themeRefSelector, loc, binder);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _nameField.SubscribeCallbackValue(OnNameChanged).AddTo(_disposables);
            _save.SubscribeCallback<ClickEvent>(OnSaveClicked).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);
            _regenerateId.SubscribeCallback<ClickEvent>(OnRegenerateIdClicked).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
            _configView.Dispose();
            _coreView.Dispose();
            _forcesView.Dispose();
            _shapeView.Dispose();
            _angleView.Dispose();
            _scaleView.Dispose();
            _colorView.Dispose();
        }

        // Escape closes it, subscribed while shown and dropped when hidden - the shape every
        // modal in this project uses, see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN.md sets for this.
        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            UnbindCurrent();
            _detachedSave = null;
            _readOnly = false;
            _save.SetEnabled(true);
        }

        /// <summary> Opens the modal on a fresh draft copy of an already-existing effect resource. </summary>
        public void Open(EffectId effectId)
        {
            if (!_gameData.ValidLevel ||
                !_gameData.Level.Resources.Effects.TryGetValue(effectId, out var effectData)) return;

            BindDraft(effectData.Copy());
            _regenerateId.style.display = DisplayStyle.Flex;
            Show();
        }

        /// <summary> Opens an effect that lives outside the level - null for a new one. Save hands the
        /// draft to <paramref name="save"/>; <paramref name="readOnly"/> only shows it. </summary>
        public void OpenDetached(EffectData effect, bool readOnly, Action<EffectData> save)
        {
            // NOT LOCALIZED, for ShapeEditorView's reason: the default lands in the effect's saved Name.
            BindDraft(effect?.Copy() ?? new EffectData { EffectId = EffectId.NewGuid(), Name = "New Effect" });
            _detachedSave = save;
            _readOnly = readOnly;
            _regenerateId.style.display = DisplayStyle.None;
            _save.SetEnabled(!readOnly);
            Show();
        }

        private void BindDraft(EffectData draft)
        {
            var effectId = draft.EffectId;
            _effectId = effectId;
            _draft = draft;
            _effectIdLabel.text = _loc.Get("editor_effect-editor_effect-id", effectId.value);
            _nameField.SetValueWithoutNotify(_draft.Name);

            // Draft mode is single-target by nature - this screen edits one copy of one preset, with
            // no selection behind it - so the group views get a one-element set.
            _draftIds[0] = effectId;
            _configView.Bind(_draftIds, _draft);
            _coreView.Bind(_draftIds, _draft);
            _forcesView.Bind(_draftIds, _draft);
            _shapeView.Bind(_draftIds, _draft);
            _angleView.Bind(_draftIds, _draft);
            _scaleView.Bind(_draftIds, _draft);
            _colorView.Bind(_draftIds, _draft);
        }

        private void UnbindCurrent()
        {
            if (!IsBound) return;
            _effectId = EffectId.Null;
            _draft = null;

            _configView.Unbind();
            _coreView.Unbind();
            _forcesView.Unbind();
            _shapeView.Unbind();
            _angleView.Unbind();
            _scaleView.Unbind();
            _colorView.Unbind();
        }

        private void OnNameChanged(ChangeEvent<string> evt)
        {
            if (!IsBound) return;
            _draft.Name = evt.newValue;
        }

        private void OnSaveClicked(ClickEvent evt)
        {
            if (_detachedSave != null)
            {
                if (_readOnly || !IsBound) return;
                var draft = _draft;
                var sink = _detachedSave;
                Hide();
                sink(draft);
                return;
            }

            if (IsBound)
            {
                if (_draft.EffectId != _effectId)
                    _effectsService.ReplaceEffectId(_effectId, _draft);
                else
                    _effectsService.UpdateEffect(_effectId, _draft);
            }

            Hide();
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();

        // Only changes the local draft's id - nothing in Level.Resources.Effects is touched until
        // Save, matching this editor's "local working copy" philosophy (see class doc comment).
        private void OnRegenerateIdClicked(ClickEvent evt)
        {
            if (!IsBound) return;
            _draft.EffectId = EffectId.NewGuid();
            _effectIdLabel.text = _loc.Get("editor_effect-editor_effect-id-was",
                _draft.EffectId.value, _effectId.value);
        }
    }
}