using System;
using BH.SDK.Rules;
using BH.Services.Root.Services;
using BH.Services.Shared.Utils;
using BH.Shared.Utils;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.UI
{
    public class FrameLabelField : IValueField<int>, IInitializable, IDisposable
    {
        private readonly Label _label;
        private readonly PlayerService _playerService;
        private readonly FieldMouseDragger<int> _dragger;
        private bool _isDragging, _isDragUpdated;

        public int value
        {
            get => Frame.Value;
            set => Frame.Value = FrameUtils.ClampFrame(value);
        }
        
        public readonly ReactiveProperty<int> Frame = new(FrameRules.MinFrame);
        
        public FrameLabelField(Label label, PlayerService playerService)
        {
            _label = label;
            _playerService = playerService;
            _dragger = new FieldMouseDragger<int>(this);
            _dragger.SetDragZone(_label);
        }
        public void Initialize()
        {
            _label.EnableInClassList(BaseField<int>.labelDraggerVariantUssClassName, true);
        }
        public void Dispose()
        {
            _label.EnableInClassList(BaseField<int>.labelDraggerVariantUssClassName, false);
        }

        public void ApplyInputDeviceDelta(Vector3 delta, DeltaSpeed speed, int startValue)
        {
            double intDragSensitivity = UIUtils.CalculateIntDragSensitivity(startValue);
            var acceleration = UIUtils.Acceleration(speed == DeltaSpeed.Fast, speed == DeltaSpeed.Slow);
            var num = value + (long)Math.Round(UIUtils.NiceDelta(delta, acceleration) * intDragSensitivity);
            SetFrameDragging(UIUtils.ClampToInt(num));
            _isDragUpdated = true;
        }
        public void StartDragging()
        {
            _isDragging = true;
        }
        public void StopDragging()
        {
            // if (_isDragging && !_isDragUpdated) Debug.Log(nameof(StopDragging));
            _isDragging = false;
            _isDragUpdated = false;
        }

        public void SetFrame(int frame)
        {
            if (_isDragging) return;
            value = frame;
            _label.text = FrameUtils.ToTimeText(value, _playerService.LevelState.Settings.Framerate);
        }
        private void SetFrameDragging(int frame)
        {
            if (!_isDragging) return;
            value = frame;
            _label.text = FrameUtils.ToTimeText(value, _playerService.LevelState.Settings.Framerate);
        }
    }
}