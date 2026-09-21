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
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    /// <summary>
    /// Modal editor for a CurveValue - hosts a draggable-point CurveEditCanvas (the actual
    /// Painter2D graph/interaction) plus a small numeric detail panel for the selected key and
    /// the Pre/Post Wrap dropdowns. Open(...) returns an IObservable that live-emits a brand-new
    /// CurveValue on every drag/add/remove/field edit, rather than a single "pick once" value or
    /// a plain callback delegate - Cancel/Close both just hide (OnCompleted), there's nothing to
    /// revert since every edit already committed.
    /// </summary>
    public class CurveEditorView : View
    {
        private static readonly List<string> WrapChoices = new()
        {
            nameof(CurveWrapMode.Default), nameof(CurveWrapMode.Once),
            nameof(CurveWrapMode.Loop), nameof(CurveWrapMode.PingPong), nameof(CurveWrapMode.ClampForever),
        };

        // The offered values, in the order the dropdown lists them - the wrapper reads
        // the selection back BY INDEX into this, never by parsing the (translated) text.
        private static readonly CurveWrapMode[] CurveWrapModeValues =
        {
            CurveWrapMode.Default, CurveWrapMode.Once, CurveWrapMode.Loop, CurveWrapMode.PingPong,
            CurveWrapMode.ClampForever
        };

        private static readonly List<string> WeightedChoices = new()
        {
            nameof(CurveWeightedMode.None), nameof(CurveWeightedMode.In),
            nameof(CurveWeightedMode.Out), nameof(CurveWeightedMode.Both),
        };

        private static readonly CurveWeightedMode[] CurveWeightedModeValues =
        {
            CurveWeightedMode.None, CurveWeightedMode.In, CurveWeightedMode.Out, CurveWeightedMode.Both,
        };


        private readonly Label _title;
        private readonly CurveEditCanvas _canvas;
        private readonly FloatField _timeField;
        private readonly FloatField _valueField;
        private readonly Toggle _broken;
        private readonly DropdownField _weighted;
        private readonly LocalizedEnumDropdown<CurveWeightedMode> _weightedChoices;
        private readonly Button _addKey;
        private readonly Button _removeKey;
        private readonly DropdownField _preWrap;
        private readonly LocalizedEnumDropdown<CurveWrapMode> _preWrapChoices;
        private readonly DropdownField _postWrap;
        private readonly LocalizedEnumDropdown<CurveWrapMode> _postWrapChoices;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(8);
        private Subject<CurveValue> _valueChanged;

        // Held, not just handed on to the dropdowns: the modal's own title is a KEY the caller
        // passes, so it is resolved here rather than by whoever opened it.
        private readonly ILocalizedText _loc;

        public CurveEditorView(EditorSettings editorSettings, VisualElement root,
            ILocalizedText loc, LocalizedBinder binder, KeybindingsService keybindings) : base(root)
        {
            _loc = loc;
            _keybindings = keybindings;

            _title = Root.Q<Label>("curve-editor-title");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            var content = Root.Q<VisualElement>("curve-editor-content");

            _canvas = new CurveEditCanvas(editorSettings) { style = { flexGrow = 1, minHeight = 220 } };
            content.Add(_canvas);

            var detailRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            _timeField = new FloatField(loc.Get("field_common_time"))
                { isDelayed = true, style = { flexGrow = 1, flexBasis = 0 } };
            binder.BindLabel(_timeField, "field_common_time");
            _valueField = new FloatField(loc.Get("field_common_value"))
                { isDelayed = true, style = { flexGrow = 1, flexBasis = 0 } };
            binder.BindLabel(_valueField, "field_common_value");
            _timeField.AddToClassList("field1");
            _valueField.AddToClassList("field1");
            detailRow.Add(_timeField);
            detailRow.Add(_valueField);
            content.Add(detailRow);

            // BOTH BELONG TO THE SELECTED KEY, not to the curve, which is what puts them beside the
            // Time/Value fields rather than beside the Pre/Post Wrap dropdowns at the bottom. They
            // are also the only two controls here an author can ignore entirely: a curve whose keys
            // are all smooth and unweighted is exactly the curve this editor used to be able to make.
            _broken = new Toggle(loc.Get("field_common_broken-tangents"));
            binder.BindLabel(_broken, "field_common_broken-tangents");
            _broken.AddToClassList("toggle1");
            _broken.StretchWidth();
            content.Add(_broken);

            _weighted = new DropdownField(loc.Get("field_common_weighted-tangents"),
                new List<string>(WeightedChoices), 0);
            _weightedChoices = new LocalizedEnumDropdown<CurveWeightedMode>(_weighted, loc,
                CurveWeightedModeValues);
            binder.BindLabel(_weighted, "field_common_weighted-tangents");
            _weighted.AddToClassList("dropdown1");
            _weighted.StretchWidth();
            content.Add(_weighted);

            var buttonRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            _addKey = new Button(OnAddClicked) { text = "Add Key" };
            _addKey.AddToClassList("btn1");
            _removeKey = new Button(OnRemoveClicked) { text = "Remove Key" };
            _removeKey.AddToClassList("btn-check-dangerous1");
            buttonRow.Add(_addKey);
            buttonRow.Add(_removeKey);
            content.Add(buttonRow);

            _preWrap = new DropdownField(loc.Get("field_common_pre-wrap"), new List<string>(WrapChoices), 0);
            _preWrapChoices = new LocalizedEnumDropdown<CurveWrapMode>(_preWrap, loc, CurveWrapModeValues);
            binder.BindLabel(_preWrap, "field_common_pre-wrap");
            _postWrap = new DropdownField(loc.Get("field_common_post-wrap"), new List<string>(WrapChoices), 0);
            _postWrapChoices = new LocalizedEnumDropdown<CurveWrapMode>(_postWrap, loc, CurveWrapModeValues);
            binder.BindLabel(_postWrap, "field_common_post-wrap");
            _preWrap.AddToClassList("dropdown1");
            _postWrap.AddToClassList("dropdown1");
            _preWrap.StretchWidth();
            _postWrap.StretchWidth();
            content.Add(_preWrap);
            content.Add(_postWrap);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _cancel.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);
            _canvas.SelectionChanged.Subscribe(_ => RefreshDetailFields()).AddTo(_disposables);
            _canvas.Changed.Subscribe(_ => OnCanvasChanged()).AddTo(_disposables);
            _timeField.SubscribeCallbackValue<float>(_ => OnDetailFieldChanged()).AddTo(_disposables);
            _valueField.SubscribeCallbackValue<float>(_ => OnDetailFieldChanged()).AddTo(_disposables);
            _broken.SubscribeCallbackValue<bool>(evt => OnBrokenChanged(evt.newValue)).AddTo(_disposables);
            _weightedChoices.Register().AddTo(_disposables);
            _weighted.SubscribeCallbackValue(OnWeightedChanged).AddTo(_disposables);
            _preWrapChoices.Register().AddTo(_disposables);
            _preWrap.SubscribeCallbackValue(OnWrapChanged).AddTo(_disposables);
            _postWrapChoices.Register().AddTo(_disposables);
            _postWrap.SubscribeCallbackValue(OnWrapChanged).AddTo(_disposables);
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
        /// Opens the editor for a CurveValue, returning an IObservable that emits a brand-new
        /// CurveValue after every drag/add/remove/field edit until Cancel/Close (OnCompleted) or
        /// until a subsequent Open call supersedes this one (also OnCompleted, since only one
        /// CurveValue can be open at a time on this shared modal). Subscribe fresh on every call
        /// to Open, same as any other short-lived UniRx stream.
        /// </summary>
        public IObservable<CurveValue> Open(string titleKey, CurveValue current)
        {
            _valueChanged?.OnCompleted();
            _valueChanged = new Subject<CurveValue>();

            _title.text = _loc.Get(titleKey);
            _canvas.SetValue(current);
            _preWrapChoices.SetValueWithoutNotify(current.PreWrapMode);
            _postWrapChoices.SetValueWithoutNotify(current.PostWrapMode);
            RefreshDetailFields();
            Show();

            return _valueChanged;
        }

        private void OnAddClicked() => _canvas.AddKey();
        private void OnRemoveClicked() => _canvas.RemoveSelected();
        private void OnDetailFieldChanged() => _canvas.SetSelectedKey(_timeField.value, _valueField.value);
        private void OnBrokenChanged(bool broken) => _canvas.SetSelectedBrokenTangents(broken);
        private void OnWeightedChanged(ChangeEvent<string> evt)
            => _canvas.SetSelectedWeightedMode(_weightedChoices.Value.Value);
        private void OnWrapChanged(ChangeEvent<string> evt) => Commit();

        private void OnCanvasChanged()
        {
            RefreshDetailFields();
            Commit();
        }

        private void RefreshDetailFields()
        {
            var key = _canvas.SelectedKey;
            var hasSelection = key != null;
            _timeField.SetEnabled(hasSelection);
            _valueField.SetEnabled(hasSelection);
            _broken.SetEnabled(hasSelection);
            _weighted.SetEnabled(hasSelection);
            _removeKey.SetEnabled(hasSelection);
            _addKey.SetEnabled(_canvas.Count < ValueRules.MaxCurveKeys);
            if (!hasSelection) return;
            _timeField.SetValueWithoutNotify(key.Time);
            _valueField.SetValueWithoutNotify(key.Value);
            _broken.SetValueWithoutNotify(key.BrokenTangents);
            _weightedChoices.SetValueWithoutNotify(key.WeightedMode);
        }

        private void Commit()
        {
            var preWrap = _preWrapChoices.Value.Value;
            var postWrap = _postWrapChoices.Value.Value;
            _valueChanged?.OnNext(new CurveValue(_canvas.CopyKeys(), preWrap, postWrap));
        }

        private void OnCloseClicked(ClickEvent evt) => Hide();
    }
}