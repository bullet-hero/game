using System;
using System.Collections.Generic;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Values
{
    /// <summary>
    /// IValueView&lt;CurveValue&gt; - a plain Add/Remove list of Time/Value keyframe rows (capped
    /// at ValueRules.MaxCurveKeys - the "Add" button hides once the cap is reached, not just a
    /// silently-clamped count field, since this cap is a hard one: CurveValue round-trips into
    /// CurveState, a fixed-size inline struct with exactly MaxCurveKeys key slots - see that
    /// struct's own FieldOffset layout) instead of a native curve-editor popup, for the same
    /// reason ColorValueView avoids ColorField: UnityEngine.UIElements.CurveField only exists in
    /// the Editor-only UnityEditor.UIElements, unusable here since this UI runs in the actual game
    /// (including mobile builds), not a Unity Editor window. Tangent/weighted-mode fields aren't
    /// exposed - editing those meaningfully needs a real curve editor; every key here is a plain
    /// point (Free tangent, None weighted mode). Row add/remove follows the same "mutate the row
    /// list in place, only Rebuild() on shape changes" shape as StringLocalizedEditorView.
    /// </summary>
    public class CurveValueView : VisualElement, IValueView<CurveValue>
    {
        private static readonly List<string> WrapChoices = new()
        {
            nameof(CurveWrapMode.Default), nameof(CurveWrapMode.Once),
            nameof(CurveWrapMode.Loop), nameof(CurveWrapMode.PingPong), nameof(CurveWrapMode.ClampForever),
        };

        private readonly VisualElement _rows;
        private readonly Button _addKey;
        private readonly DropdownField _preWrap;
        private readonly DropdownField _postWrap;

        private readonly List<CurveKeyframeValue> _current = new();
        private readonly CompositeDisposable _disposables = new(8);
        private readonly Subject<CurveValue> _valueChanged = new();
        public IObservable<CurveValue> ValueChanged => _valueChanged;

        public bool IsBind { get; private set; }

        public CurveValueView()
        {
            _rows = new VisualElement { style = { flexGrow = 1 } };
            Add(_rows);

            _addKey = new Button(OnAddClicked) { text = "Add Key" };
            _addKey.AddToClassList("btn1");
            Add(_addKey);

            _preWrap = new DropdownField("Pre Wrap", new List<string>(WrapChoices), 0);
            _postWrap = new DropdownField("Post Wrap", new List<string>(WrapChoices), 0);
            _preWrap.AddToClassList("dropdown1");
            _postWrap.AddToClassList("dropdown1");
            _preWrap.StretchWidth();
            _postWrap.StretchWidth();
            Add(_preWrap);
            Add(_postWrap);

            _preWrap.SubscribeCallbackValue(OnWrapChanged).AddTo(_disposables);
            _postWrap.SubscribeCallbackValue(OnWrapChanged).AddTo(_disposables);
        }

        public void Bind(CurveValue value)
        {
            IsBind = true;
            _current.Clear();
            foreach (var key in value.KeyFrames)
                _current.Add(key.Copy());

            _preWrap.SetValueWithoutNotify(value.PreWrapMode.ToString());
            _postWrap.SetValueWithoutNotify(value.PostWrapMode.ToString());
            Rebuild();
        }
        public void Unbind()
        {
            IsBind = false;
            _current.Clear();
            _rows.Clear();
        }

        private void Rebuild()
        {
            _rows.Clear();
            for (var i = 0; i < _current.Count; i++)
                _rows.Add(CreateRow(i));
            _addKey.style.display = _current.Count < ValueRules.MaxCurveKeys ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Row elements/closures are only (re)created here, right after _current's shape (index
        // count) actually changed (Add/Remove) - a plain field edit below mutates _current[index]
        // in place and commits WITHOUT rebuilding, so typing never gets its field's focus/cursor
        // yanked out from under it (same reasoning as StringLocalizedEditorView.CreateRow).
        private VisualElement CreateRow(int index)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexGrow = 1 } };

            var time = new FloatField("Time") { value = _current[index].Time, isDelayed = true, style = { flexGrow = 1, flexBasis = 0 } };
            var value = new FloatField("Value") { value = _current[index].Value, isDelayed = true, style = { flexGrow = 1, flexBasis = 0 } };
            var remove = new Button(() => OnRemoveClicked(index)) { text = "X" };
            remove.AddToClassList("btn-check-dangerous1");
            remove.style.width = 32;

            time.RegisterValueChangedCallback(evt => OnTimeChanged(index, evt.newValue));
            value.RegisterValueChangedCallback(evt => OnValueChanged(index, evt.newValue));

            row.Add(time);
            row.Add(value);
            row.Add(remove);
            return row;
        }

        private void OnTimeChanged(int index, float newTime)
        {
            var clamped = Mathf.Clamp(newTime, ValueRules.MinCurveTime, ValueRules.MaxCurveTime);
            var key = _current[index];
            _current[index] = new CurveKeyframeValue(clamped, key.Value, key.WeightedMode, key.TangentMode,
                key.InTangent, key.OutTangent, key.InWeight, key.OutWeight);
            Commit();
        }
        private void OnValueChanged(int index, float newValue)
        {
            var key = _current[index];
            _current[index] = new CurveKeyframeValue(key.Time, newValue, key.WeightedMode, key.TangentMode,
                key.InTangent, key.OutTangent, key.InWeight, key.OutWeight);
            Commit();
        }
        private void OnAddClicked()
        {
            if (!IsBind || _current.Count >= ValueRules.MaxCurveKeys) return;
            _current.Add(new CurveKeyframeValue(0f, 0f));
            Rebuild();
            Commit();
        }
        private void OnRemoveClicked(int index)
        {
            if (!IsBind) return;
            _current.RemoveAt(index);
            Rebuild();
            Commit();
        }
        private void OnWrapChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;
            Commit();
        }

        private void Commit()
        {
            var preWrap = (CurveWrapMode)Enum.Parse(typeof(CurveWrapMode), _preWrap.value);
            var postWrap = (CurveWrapMode)Enum.Parse(typeof(CurveWrapMode), _postWrap.value);
            _valueChanged.OnNext(new CurveValue(_current.CopyList(), preWrap, postWrap));
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _valueChanged.Dispose();
        }
    }
}
