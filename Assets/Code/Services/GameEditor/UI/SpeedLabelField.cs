using System;
using BH.SDK.Rules;
using BH.Services.Root.Services;
using BH.Services.Shared.UI;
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
        private readonly PointerScrubService _scrub;
        private bool _isDragging, _isDragUpdated;

        public float value
        {
            get => Speed.Value;
            set => Speed.Value = FrameUtils.FormatSpeed(value);
        }

        public readonly ReactiveProperty<float> Speed = new(FrameRules.DefaultSpeed);

        private readonly Subject<float> _speedEdited = new();

        /// <summary> Fires only when the AUTHOR moved this field, never when it is mirroring
        /// PlayData - same two-way-binding rule as FrameLabelField.FrameEdited, and here the value
        /// is quantized to SpeedStep on the way in, so echoing it back would edit playback. </summary>
        public IObservable<float> SpeedEdited => _speedEdited;

        public SpeedLabelField(Label label, Button left, Button right, PointerScrubService scrub, string title)
        {
            _label = label;
            _left = left;
            _right = right;
            _scrub = scrub;

            // THE MOUSE HALF, AND ONLY WHERE THERE IS A MOUSE. It is not merely useless on a phone:
            // UI Toolkit sends compatibility mouse events for the primary touch, so the dragger
            // starts from a finger and then never receives the MouseUp that ends it - see
            // PointerScrubService.IsMobile for the whole mechanism and what it cost.
            if (!_scrub.IsMobile)
            {
                _dragger = new FieldMouseDragger<float>(this);
                _dragger.SetDragZone(_label);
            }

            // The finger half, which no built-in covers - a runtime panel's own drag machinery is
            // mouse-only. See PointerScrubService.
            _scrub.RegisterZone(_label, this, title, FieldInputKind.Decimal);
        }

        public void Initialize()
        {
            _label.EnableInClassList(BaseField<int>.labelDraggerVariantUssClassName, true);
            _left.RegisterCallback<ClickEvent>(OnLeftClicked);
            _right.RegisterCallback<ClickEvent>(OnRightClicked);
        }

        public void Dispose()
        {
            _scrub.UnregisterZone(_label);
            _label.EnableInClassList(BaseField<int>.labelDraggerVariantUssClassName, false);
            _left.UnregisterCallback<ClickEvent>(OnLeftClicked);
            _right.UnregisterCallback<ClickEvent>(OnRightClicked);
            _speedEdited.Dispose();
        }

        public void ApplyInputDeviceDelta(Vector3 delta, DeltaSpeed speed, float startValue)
        {
            var floatDragSensitivity = UIUtils.CalculateFloatDragSensitivity(startValue);
            var acceleration = UIUtils.Acceleration(speed == DeltaSpeed.Fast, speed == DeltaSpeed.Slow);
            var num = UIUtils.RoundBasedOnMinimumDifference(
                value + UIUtils.NiceDelta(delta, acceleration) * floatDragSensitivity, floatDragSensitivity);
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

        /// <summary> Mirrors PlayData into the field - display only, see SpeedEdited. </summary>
        public void SetSpeedWithoutNotify(float speed)
        {
            if (_isDragging) return;
            Apply(speed);
        }

        private void SetSpeedDragging(float speed)
        {
            if (!_isDragging) return;
            Apply(speed);
            _speedEdited.OnNext(value);
        }

        private void Apply(float speed)
        {
            value = speed;
            _label.text = FrameUtils.ToSpeedText(value);
        }

        // The arrows ARE the author editing, so unlike the mirror path they report it.
        private void OnLeftClicked(ClickEvent evt)
        {
            Apply(value - FrameRules.SpeedStep);
            _speedEdited.OnNext(value);
        }

        private void OnRightClicked(ClickEvent evt)
        {
            Apply(value + FrameRules.SpeedStep);
            _speedEdited.OnNext(value);
        }
    }
}