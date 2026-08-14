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

        private readonly Foldout _foldout;
        private readonly DropdownField _type;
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

        private int _frame;
        private EaseType _ease;
        private ScreenLimitType _currentType;

        public bool IsBind { get; private set; }
        public bool HasEase => true;
        public EaseType CurrentEase => _ease;

        public InspectorEventKeyScreenLimitView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _foldout = root.Q<Foldout>("keyframe-screenlimit-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _type = new DropdownField("Type") { choices = new List<string>(TypeChoices) };
            _type.AddToClassList("dropdown1");
            _type.style.flexGrow = 1;
            _type.style.width = new StyleLength(new Length(100f, LengthUnit.Percent));
            // Both variants store a ScreenAspect, so every one of these six carries the very same
            // ScreenAspect.Width/Height rule.
            var width = ValueRange.Of(ValueRules.MinAspectWidth, ValueRules.MaxAspectWidth);
            var height = ValueRange.Of(ValueRules.MinAspectHeight, ValueRules.MaxAspectHeight);

            _panelFixed = new VisualElement();
            _fixedWidth = new BoundedIntFieldRow("Width", width,
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "ScreenLimit.Fixed.Width");
            _fixedHeight = new BoundedIntFieldRow("Height", height,
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "ScreenLimit.Fixed.Height");
            _panelFixed.Add(_fixedWidth);
            _panelFixed.Add(_fixedHeight);

            _panelBounds = new VisualElement();
            _minWidth = new BoundedIntFieldRow("Min Width", width,
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "ScreenLimit.Bounds.MinWidth");
            _minHeight = new BoundedIntFieldRow("Min Height", height,
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "ScreenLimit.Bounds.MinHeight");
            _maxWidth = new BoundedIntFieldRow("Max Width", width,
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "ScreenLimit.Bounds.MaxWidth");
            _maxHeight = new BoundedIntFieldRow("Max Height", height,
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "ScreenLimit.Bounds.MaxHeight");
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
            _type.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
        }

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.Events.ScreenLimits;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _ease = keyframe.Ease;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            ApplyScreenLimit(keyframe.ScreenLimit);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _foldout.style.display = DisplayStyle.None;
        }

        public void SetEase(EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            Execute();
        }

        private void ApplyScreenLimit(IScreenLimit screenLimit)
        {
            _currentType = screenLimit.GetModelType();
            _type.SetValueWithoutNotify(_currentType.ToString());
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

            _currentType = (ScreenLimitType)Enum.Parse(typeof(ScreenLimitType), evt.newValue);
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
            IScreenLimit screenLimit = _currentType switch
            {
                ScreenLimitType.Fixed => new ScreenLimitFixed(new ScreenAspect(_fixedWidth.Value, _fixedHeight.Value)),
                ScreenLimitType.Bounds => new ScreenLimitBounds(
                    new ScreenAspect(_minWidth.Value, _minHeight.Value),
                    new ScreenAspect(_maxWidth.Value, _maxHeight.Value)),
                _ => new ScreenLimitNone(),
            };
            var keyframe = new ScreenLimitKey(screenLimit, _frame, _ease);
            var operation = _operationPool.Get<OpGameKeyScreenLimitValue>();
            operation.Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<ScreenLimitKey> list, int frame)
        {
            var lo = 0;
            var hi = list.Count - 1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                var midFrame = list[mid].Frame;
                if (midFrame == frame) return mid;
                if (midFrame < frame) lo = mid + 1;
                else hi = mid - 1;
            }
            return -1;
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
