using System;
using BH.SDK.Rules;
using BH.Services.Shared.Utils;
using BH.Shared.Utils;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.UI
{
    public class SpeedLabelField : IValueField<float>, IInitializable, IDisposable
    {
        private readonly Label _label;
        private readonly Button _left;
        private readonly Button _right;
        private readonly FieldMouseDragger<float> _dragger;
        private bool _isDragging, _isDragUpdated;

        public float value
        {
            get => Speed.Value;
            set => Speed.Value = FrameUtils.FormatSpeed(value);
        }

        public readonly ReactiveProperty<float> Speed = new(FrameRules.DefaultSpeed);

        public SpeedLabelField(Label label, Button left, Button right)
        {
            _label = label;
            _left = left;
            _right = right;
            _dragger = new FieldMouseDragger<float>(this);
            _dragger.SetDragZone(_label);
        }
        public void Initialize()
        {
            _label.EnableInClassList(BaseField<int>.labelDraggerVariantUssClassName, true);
            _left.RegisterCallback<ClickEvent>(OnLeftClicked);
            _right.RegisterCallback<ClickEvent>(OnRightClicked);
        }
        public void Dispose()
        {
            _label.EnableInClassList(BaseField<int>.labelDraggerVariantUssClassName, false);
            _left.UnregisterCallback<ClickEvent>(OnLeftClicked);
            _right.UnregisterCallback<ClickEvent>(OnRightClicked);
        }

        public void ApplyInputDeviceDelta(Vector3 delta, DeltaSpeed speed, float startValue)
        {
            var floatDragSensitivity = UIUtils.CalculateFloatDragSensitivity(startValue);
            var acceleration = UIUtils.Acceleration(speed == DeltaSpeed.Fast, speed == DeltaSpeed.Slow);
            var num = UIUtils.RoundBasedOnMinimumDifference(value + UIUtils.NiceDelta(delta, acceleration) * floatDragSensitivity, floatDragSensitivity);
            SetSpeedDragging(UIUtils.ClampToFloat(num));
            _isDragUpdated = true;
        }

        public void StartDragging()
        {
            _isDragging = true;
        }

        public void StopDragging()
        {
            if (_isDragging && !_isDragUpdated)
            {
                SetSpeedDragging(FrameRules.DefaultSpeed);
            }
            _isDragging = false;
            _isDragUpdated = false;
        }

        public void SetSpeed(float speed)
        {
            if (_isDragging) return;
            value = speed;
            _label.text = FrameUtils.ToSpeedText(value);
        }
        private void SetSpeedDragging(float speed)
        {
            if (!_isDragging) return;
            value = speed;
            _label.text = FrameUtils.ToSpeedText(value);
        }

        private void OnLeftClicked(ClickEvent evt)
        {
            SetSpeed(value - FrameRules.SpeedStep);
        }
        private void OnRightClicked(ClickEvent evt)
        {
            SetSpeed(value + FrameRules.SpeedStep);
        }
    }
}