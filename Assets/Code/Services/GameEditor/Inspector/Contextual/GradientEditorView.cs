using System;
using System.Collections.Generic;
using BH.GameEditor.Composites;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Shared.Localization;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    /// <summary>
    /// Modal editor for a GradientValue - hosts a draggable GradientEditCanvas (a bar with
    /// independent color/alpha stops, the actual Painter2D graph/interaction) plus a numeric
    /// detail panel that switches between a Time+RGB row (color stop selected - RGB only, not
    /// RGBA, since Gradient evaluation never reads a color key's own alpha) and a Time+Alpha row
    /// (alpha stop selected), and the Mode/Color Space dropdowns. Same shape as
    /// CurveEditorView: Open(...) returns an IObservable that live-emits a brand-new GradientValue
    /// on every drag/add/remove/field edit - Cancel/Close both just hide (OnCompleted), there's
    /// nothing to revert since every edit already committed.
    /// </summary>
    public class GradientEditorView : View
    {
        private static readonly List<string> ModeChoices = new()
        {
            nameof(GradientInterpolationMode.Blend), nameof(GradientInterpolationMode.Fixed),
            nameof(GradientInterpolationMode.PerceptualBlend),
        };

        // The offered values, in the order the dropdown lists them - the wrapper reads
        // the selection back BY INDEX into this, never by parsing the (translated) text.
        private static readonly GradientInterpolationMode[] GradientInterpolationModeValues =
        {
            GradientInterpolationMode.Blend, GradientInterpolationMode.Fixed, GradientInterpolationMode.PerceptualBlend
        };

        private static readonly List<string> ColorSpaceChoices = new()
        {
            nameof(GradientColorSpace.Gamma), nameof(GradientColorSpace.Linear),
        };

        // The offered values, in the order the dropdown lists them - the wrapper reads
        // the selection back BY INDEX into this, never by parsing the (translated) text.
        private static readonly GradientColorSpace[] GradientColorSpaceValues =
            { GradientColorSpace.Gamma, GradientColorSpace.Linear };


        private readonly Label _title;
        private readonly GradientEditCanvas _canvas;

        private readonly VisualElement _colorDetailRow;
        private readonly FloatField _colorTimeField;
        private readonly Vector3Field _colorField;
        private readonly VisualElement _alphaDetailRow;
        private readonly FloatField _alphaTimeField;
        private readonly FloatField _alphaValueField;

        private readonly Button _addColorKey;
        private readonly Button _addAlphaKey;
        private readonly Button _removeKey;
        private readonly DropdownField _mode;
        private readonly LocalizedEnumDropdown<GradientInterpolationMode> _modeChoices;
        private readonly DropdownField _colorSpace;
        private readonly LocalizedEnumDropdown<GradientColorSpace> _colorSpaceChoices;
        private readonly Button _done;
        private readonly Button _close;

        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(8);
        private Subject<GradientValue> _valueChanged;

        // Held, not just handed on to the dropdowns: the modal's own title is a KEY the caller
        // passes, so it is resolved here rather than by whoever opened it.
        private readonly ILocalizedText _loc;

        public GradientEditorView(EditorSettings editorSettings, VisualElement root,
            ILocalizedText loc, LocalizedBinder binder, KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _loc = loc;

            _title = Root.Q<Label>("gradient-editor-title");
            _done = Root.Q<Button>("done");
            _close = Root.Q<Button>("close");

            var content = Root.Q<VisualElement>("gradient-editor-content");

            _canvas = new GradientEditCanvas(editorSettings) { style = { flexGrow = 1, minHeight = 120 } };
            content.Add(_canvas);

            _colorDetailRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            _colorTimeField = new FloatField(loc.Get("field_common_time"))
                { isDelayed = true, style = { flexGrow = 1, flexBasis = 0 } };
            binder.BindLabel(_colorTimeField, "field_common_time");
            _colorField = new Vector3Field(loc.Get("field_common_rgb"))
                { isDelayed = true, style = { flexGrow = 1, flexBasis = 0 } };
            binder.BindLabel(_colorField, "field_common_rgb");
            _colorTimeField.AddToClassList("field1");

            // A Vector3Field is a COMPOSITE - `.field1` styles `.unity-base-text-field__*`, which a
            // composite's own label and input wrapper are not, so it landed on the element and
            // changed nothing visible. `.field-composite1` is the same design for the other shape.
            _colorField.AddToClassList("field-composite1");
            _colorDetailRow.Add(_colorTimeField);
            _colorDetailRow.Add(_colorField);
            content.Add(_colorDetailRow);

            _alphaDetailRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            _alphaTimeField = new FloatField(loc.Get("field_common_time"))
                { isDelayed = true, style = { flexGrow = 1, flexBasis = 0 } };
            binder.BindLabel(_alphaTimeField, "field_common_time");
            _alphaValueField = new FloatField(loc.Get("field_common_alpha"))
                { isDelayed = true, style = { flexGrow = 1, flexBasis = 0 } };
            binder.BindLabel(_alphaValueField, "field_common_alpha");
            _alphaTimeField.AddToClassList("field1");
            _alphaValueField.AddToClassList("field1");
            _alphaDetailRow.Add(_alphaTimeField);
            _alphaDetailRow.Add(_alphaValueField);
            content.Add(_alphaDetailRow);

            var buttonRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            _addColorKey = new Button(OnAddColorClicked)
                { text = loc.Get("editor_gradient-editor_add-color-key") };
            binder.BindText(_addColorKey, "editor_gradient-editor_add-color-key");
            _addColorKey.AddToClassList("btn1");
            _addAlphaKey = new Button(OnAddAlphaClicked)
                { text = loc.Get("editor_gradient-editor_add-alpha-key") };
            binder.BindText(_addAlphaKey, "editor_gradient-editor_add-alpha-key");
            _addAlphaKey.AddToClassList("btn1");
            _removeKey = new Button(OnRemoveClicked)
                { text = loc.Get("editor_gradient-editor_remove-key") };
            binder.BindText(_removeKey, "editor_gradient-editor_remove-key");
            _removeKey.AddToClassList("btn-check-dangerous1");
            buttonRow.Add(_addColorKey);
            buttonRow.Add(_addAlphaKey);
            buttonRow.Add(_removeKey);
            content.Add(buttonRow);

            _mode = new DropdownField(loc.Get("field_common_mode"), new List<string>(ModeChoices), 0);
            _modeChoices =
                new LocalizedEnumDropdown<GradientInterpolationMode>(_mode, loc, GradientInterpolationModeValues);
            binder.BindLabel(_mode, "field_common_mode");
            _colorSpace = new DropdownField(loc.Get("field_common_color-space"), new List<string>(ColorSpaceChoices),
                0);
            _colorSpaceChoices =
                new LocalizedEnumDropdown<GradientColorSpace>(_colorSpace, loc, GradientColorSpaceValues);
            binder.BindLabel(_colorSpace, "field_common_color-space");
            _mode.AddToClassList("dropdown1");
            _colorSpace.AddToClassList("dropdown1");
            _mode.StretchWidth();
            _colorSpace.StretchWidth();
            content.Add(_mode);
            content.Add(_colorSpace);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _done.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);
            _canvas.SelectionChanged.Subscribe(_ => RefreshDetailFields()).AddTo(_disposables);
            _canvas.Changed.Subscribe(_ => OnCanvasChanged()).AddTo(_disposables);
            _colorTimeField.SubscribeCallbackValue<float>(_ => OnColorDetailChanged()).AddTo(_disposables);
            _colorField.SubscribeCallbackValue<Vector3>(_ => OnColorDetailChanged()).AddTo(_disposables);
            _alphaTimeField.SubscribeCallbackValue<float>(_ => OnAlphaDetailChanged()).AddTo(_disposables);
            _alphaValueField.SubscribeCallbackValue<float>(_ => OnAlphaDetailChanged()).AddTo(_disposables);
            _modeChoices.Register().AddTo(_disposables);
            _mode.SubscribeCallbackValue(OnEnumChanged).AddTo(_disposables);
            _colorSpaceChoices.Register().AddTo(_disposables);
            _colorSpace.SubscribeCallbackValue(OnEnumChanged).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
            _valueChanged?.Dispose();
            _canvas.Dispose();
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN.md sets for this.
        protected override bool DetachWhenHidden => true;

        // Escape closes it, subscribed while shown and dropped when hidden - the shape every
        // modal in this project uses, see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            _valueChanged?.OnCompleted();
            _valueChanged = null;
            _canvas.ClearCanvas();
        }

        /// <summary>
        /// Opens the editor for a GradientValue, returning an IObservable that emits a brand-new
        /// GradientValue after every drag/add/remove/field edit until Cancel/Close (OnCompleted)
        /// or until a subsequent Open call supersedes this one. Subscribe fresh on every call to
        /// Open, same as CurveEditorView.
        /// </summary>
        public IObservable<GradientValue> Open(string titleKey, GradientValue current)
        {
            _valueChanged?.OnCompleted();
            _valueChanged = new Subject<GradientValue>();

            _title.text = _loc.Get(titleKey);
            _canvas.SetValue(current);
            _modeChoices.SetValueWithoutNotify(current.Mode);
            _colorSpaceChoices.SetValueWithoutNotify(current.ColorSpace);
            RefreshDetailFields();
            Show();

            return _valueChanged;
        }

        private void OnAddColorClicked() => _canvas.AddColorKey();
        private void OnAddAlphaClicked() => _canvas.AddAlphaKey();
        private void OnRemoveClicked() => _canvas.RemoveSelected();

        private void OnColorDetailChanged()
        {
            var c = Clamp01(_colorField.value);
            // A is unused by Gradient evaluation (see GradientEditCanvas.OnGenerateVisualContent's
            // comment) - always written as 1 rather than carried forward from whatever the model
            // happened to hold, since nothing meaningful reads it back.
            _canvas.SetSelectedColor(_colorTimeField.value, new Color4Value(c.x, c.y, c.z, 1f));
        }

        private void OnAlphaDetailChanged()
        {
            _canvas.SetSelectedAlpha(_alphaTimeField.value, Mathf.Clamp01(_alphaValueField.value));
        }

        private void OnEnumChanged(ChangeEvent<string> evt) => Commit();

        private void OnCanvasChanged()
        {
            RefreshDetailFields();
            Commit();
        }

        private void RefreshDetailFields()
        {
            var kind = _canvas.SelectedKind;
            _colorDetailRow.style.display =
                kind == GradientEditCanvas.StopKind.Color ? DisplayStyle.Flex : DisplayStyle.None;
            _alphaDetailRow.style.display =
                kind == GradientEditCanvas.StopKind.Alpha ? DisplayStyle.Flex : DisplayStyle.None;
            _removeKey.SetEnabled(kind != GradientEditCanvas.StopKind.None);
            _addColorKey.SetEnabled(_canvas.ColorCount < ValueRules.MaxGradientKeys);
            _addAlphaKey.SetEnabled(_canvas.AlphaCount < ValueRules.MaxGradientKeys);

            switch (kind)
            {
                case GradientEditCanvas.StopKind.Color:
                    var colorKey = _canvas.SelectedColorKey;
                    _colorTimeField.SetValueWithoutNotify(colorKey.Time);
                    _colorField.SetValueWithoutNotify(new Vector3(colorKey.Color4.R, colorKey.Color4.G,
                        colorKey.Color4.B));
                    break;
                case GradientEditCanvas.StopKind.Alpha:
                    var alphaKey = _canvas.SelectedAlphaKey;
                    _alphaTimeField.SetValueWithoutNotify(alphaKey.Time);
                    _alphaValueField.SetValueWithoutNotify(alphaKey.Alpha);
                    break;
            }
        }

        private static Vector3 Clamp01(Vector3 value) => new(
            Mathf.Clamp01(value.x), Mathf.Clamp01(value.y), Mathf.Clamp01(value.z));

        private void Commit()
        {
            var mode = _modeChoices.Value.Value;
            var colorSpace = _colorSpaceChoices.Value.Value;
            _valueChanged?.OnNext(new GradientValue(_canvas.CopyColorKeys(), _canvas.CopyAlphaKeys(), mode,
                colorSpace));
        }

        private void OnCloseClicked(ClickEvent evt) => Hide();
    }
}