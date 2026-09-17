using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Shared.Localization;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Hand-rolled leaf for GameEvents.ScreenLimits - ScreenLimitKey.ScreenLimit is polymorphic
    /// (IScreenLimit: None/Fixed/Bounds), same "type dropdown + per-type panel" shape as
    /// InspectorKeyColorView's Color4X4KeyType switch, just a genuinely new dropdown/panel pair
    /// since IScreenLimit isn't one of the generic Composites/Values IValueView&lt;T&gt; types.
    /// </summary>
    public class InspectorEventKeyScreenLimitView : IInspectorEventKeyTrackView
    {
        private static readonly List<string> TypeChoices = new(Enum.GetNames(typeof(ScreenLimitType)));
        // The offered values, in the order the dropdown lists them - the wrapper reads the
        // selection back BY INDEX into this, never by parsing the (translated) text.
        private static readonly ScreenLimitType[] ScreenLimitTypeValues = (ScreenLimitType[])Enum.GetValues(typeof(ScreenLimitType));


        private readonly Foldout _foldout;
        private readonly DropdownField _type;
        private readonly LocalizedEnumDropdown<ScreenLimitType> _typeChoices;
        private readonly VisualElement _panelFixed;
        private readonly BoundedIntFieldRow _fixedWidth;
        private readonly BoundedIntFieldRow _fixedHeight;
        private readonly VisualElement _panelBounds;
        private readonly BoundedIntFieldRow _minWidth;
        private readonly BoundedIntFieldRow _minHeight;
        private readonly BoundedIntFieldRow _maxWidth;
        private readonly BoundedIntFieldRow _maxHeight;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(8);

        private readonly List<int> _frames = new();
        private readonly List<ScreenLimitKey> _keyframes = new();

        private EaseType _ease;
        private ScreenLimitType _currentType;

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => true;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than
        // one of them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        public InspectorEventKeyScreenLimitView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _foldout = root.Q<Foldout>("keyframe-screenlimit-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _type = new DropdownField(loc.Get("field_common_type")) { choices = new List<string>(TypeChoices) };
            _typeChoices = new LocalizedEnumDropdown<ScreenLimitType>(_type, loc, ScreenLimitTypeValues);
            binder.BindLabel(_type, "field_common_type");
            _type.AddToClassList("dropdown1");
            _type.style.flexGrow = 1;
            _type.style.width = new StyleLength(new Length(100f, LengthUnit.Percent));
            // Both variants store a ScreenAspect, so every one of these six carries the very same
            // ScreenAspect.Width/Height rule.
            var width = ValueRange.Of(ValueRules.MinAspectWidth, ValueRules.MaxAspectWidth);
            var height = ValueRange.Of(ValueRules.MinAspectHeight, ValueRules.MaxAspectHeight);

            _panelFixed = new VisualElement();
            _fixedWidth = new BoundedIntFieldRow(loc.Get("field_common_width"), width,
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "ScreenLimit.Fixed.Width");
            _fixedHeight = new BoundedIntFieldRow(loc.Get("field_common_height"), height,
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "ScreenLimit.Fixed.Height");
            _panelFixed.Add(_fixedWidth);
            _panelFixed.Add(_fixedHeight);

            _panelBounds = new VisualElement();
            _minWidth = new BoundedIntFieldRow(loc.Get("field_common_min-width"), width,
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "ScreenLimit.Bounds.MinWidth");
            _minHeight = new BoundedIntFieldRow(loc.Get("field_common_min-height"), height,
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "ScreenLimit.Bounds.MinHeight");
            _maxWidth = new BoundedIntFieldRow(loc.Get("field_common_max-width"), width,
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "ScreenLimit.Bounds.MaxWidth");
            _maxHeight = new BoundedIntFieldRow(loc.Get("field_common_max-height"), height,
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "ScreenLimit.Bounds.MaxHeight");
            _panelBounds.Add(_minWidth);
            _panelBounds.Add(_minHeight);
            _panelBounds.Add(_maxWidth);
            _panelBounds.Add(_maxHeight);

            _foldout.Add(_type);
            _foldout.Add(_panelFixed);
            _foldout.Add(_panelBounds);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _fixedWidth.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _fixedHeight.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _minWidth.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _minHeight.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _maxWidth.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _maxHeight.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _typeChoices.Register().AddTo(_disposables);
            _type.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
        }

        public void Bind(IReadOnlyList<int> frames)
        {
            KeyTrackMultiEdit.Collect(_gameData.Level.Game.Events.ScreenLimits, frames, _frames, _keyframes);
            if (_frames.Count == 0)
            {
                Unbind();
                return;
            }

            var keyframe = _keyframes[0];
            _ease = keyframe.Ease;
            CurrentEase = MixedValue.TryGetCommon(_keyframes, k => k.Ease, out var commonEase)
                ? commonEase : null;

            _foldout.style.display = DisplayStyle.Flex;
            ApplyScreenLimit(keyframe.ScreenLimit);
        }
        public void Unbind()
        {
            _frames.Clear();
            _keyframes.Clear();
            CurrentEase = null;
            _foldout.style.display = DisplayStyle.None;
        }

        public void AddSetEase(GroupBuilder builder, EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            CurrentEase = ease;
            AddEdits(builder);
        }

        private void ApplyScreenLimit(IScreenLimit screenLimit)
        {
            _currentType = screenLimit.GetModelType();
            _typeChoices.SetValueWithoutNotify(_currentType);
            UpdatePanels();

            switch (_currentType)
            {
                case ScreenLimitType.Fixed:
                    var fixedLimit = (ScreenLimitFixed)screenLimit;
                    _fixedWidth.SetValueWithoutNotify(fixedLimit.Aspect.Width);
                    _fixedHeight.SetValueWithoutNotify(fixedLimit.Aspect.Height);
                    break;
                case ScreenLimitType.Bounds:
                    var bounds = (ScreenLimitBounds)screenLimit;
                    _minWidth.SetValueWithoutNotify(bounds.MinAspect.Width);
                    _minHeight.SetValueWithoutNotify(bounds.MinAspect.Height);
                    _maxWidth.SetValueWithoutNotify(bounds.MaxAspect.Width);
                    _maxHeight.SetValueWithoutNotify(bounds.MaxAspect.Height);
                    break;
            }
        }
        private void UpdatePanels()
        {
            _panelFixed.style.display = _currentType == ScreenLimitType.Fixed ? DisplayStyle.Flex : DisplayStyle.None;
            _panelBounds.style.display = _currentType == ScreenLimitType.Bounds ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnTypeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;

            _currentType = _typeChoices.Value.Value;
            UpdatePanels();

            // Seed with the SDK's own ScreenAspect() defaults (same 16:9 a fresh ScreenAspect()
            // would use) rather than leaving the fields at 0 - a 0 Width/Height would make
            // ScreenAspect.IsValid() false and GetAspect() fall back to an all-covering 0 aspect,
            // which is correct behavior for a genuinely broken aspect but not a sensible starting
            // point right after switching the dropdown into Fixed/Bounds.
            switch (_currentType)
            {
                case ScreenLimitType.Fixed:
                    _fixedWidth.SetValueWithoutNotify(ValueRules.DefaultAspectWidth);
                    _fixedHeight.SetValueWithoutNotify(ValueRules.DefaultAspectHeight);
                    break;
                case ScreenLimitType.Bounds:
                    _minWidth.SetValueWithoutNotify(ValueRules.DefaultAspectWidth);
                    _minHeight.SetValueWithoutNotify(ValueRules.DefaultAspectHeight);
                    _maxWidth.SetValueWithoutNotify(ValueRules.DefaultAspectWidth);
                    _maxHeight.SetValueWithoutNotify(ValueRules.DefaultAspectHeight);
                    break;
            }

            Execute();
        }
        private void OnFieldChanged(int value)
        {
            if (!IsBind) return;
            Execute();
        }
        private void Execute()
        {
            if (!IsBind) return;

            using var group = _editor.BeginGroup(_operationPool, _gameData);
            AddEdits(group);
            group.Commit();
        }

        // A fresh keyframe per bound frame, never one shared instance: a keyframe carries its own
        // Frame, so reusing one would move every selected key onto the representative's frame.
        private void AddEdits(GroupBuilder builder)
        {
            IScreenLimit screenLimit = _currentType switch
            {
                ScreenLimitType.Fixed => new ScreenLimitFixed(new ScreenAspect(_fixedWidth.Value, _fixedHeight.Value)),
                ScreenLimitType.Bounds => new ScreenLimitBounds(
                    new ScreenAspect(_minWidth.Value, _minHeight.Value),
                    new ScreenAspect(_maxWidth.Value, _maxHeight.Value)),
                _ => new ScreenLimitNone(),
            };
            KeyTrackMultiEdit.AddEventEdits<OpGameKeyScreenLimitValue>(builder, _frames,
                frame => new ScreenLimitKey(screenLimit, frame, _ease));
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _fixedWidth.Dispose();
            _fixedHeight.Dispose();
            _minWidth.Dispose();
            _minHeight.Dispose();
            _maxWidth.Dispose();
            _maxHeight.Dispose();
        }
    }
}
