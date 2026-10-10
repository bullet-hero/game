using System;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;
using BH.Services.GameEditor.Utils;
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
    public class FrameLabelField : IValueField<int>, IInitializable, IDisposable
    {
        private readonly Label _label;
        private readonly PlayerService _playerService;
        private readonly PointerScrubService _scrub;
        private bool _isDragging;

        /// <summary> Sub-frame movement carried between the moves of one drag - see FrameScrubMath.
        /// Reset per drag rather than per move, which is what makes it an accumulator. </summary>
        private float _dragRemainder;

        public int value
        {
            get => Frame.Value;
            set => Frame.Value = ClampIntoLevel(value);
        }

        // The level's end is a ceiling applied here, not by FrameEdited readers: a stroke past it would
        // keep accumulating. PlayerService is the authority (a prefab's own length never enters).
        // A degenerate duration yields no ceiling; the floor still holds.
        private int ClampIntoLevel(int frame)
        {
            frame = FrameUtils.ClampFrame(frame);

            var lastFrame = FrameRules.LastFrameOf(_playerService.FrameDuration);
            return lastFrame < FrameRules.MinFrame ? frame : Mathf.Min(frame, lastFrame);
        }

        public readonly ReactiveProperty<int> Frame = new(FrameRules.MinFrame);

        private readonly Subject<int> _frameEdited = new();

        // Frame changes by drag AND by the per-Tick mirror; a clock write-back may only follow the drag:
        // a frame is a snapped time, so writing it back loses ~11% of real time at 60fps and desyncs
        // audio (same trap: TimeArrowDrawer.SetFrameWithoutNotify).

        /// <summary> Fires only when the AUTHOR moved this field, never when it is following the
        /// playhead. Subscribe to this, not to Frame, to drive playback. </summary>
        public IObservable<int> FrameEdited => _frameEdited;

        public FrameLabelField(Label label, PlayerService playerService, PointerScrubService scrub,
            string title)
        {
            _label = label;
            _playerService = playerService;
            _scrub = scrub;

            // Mouse dragger only where there is a mouse: a touch also sends compatibility mouse events,
            // the dragger takes the capture, and its MouseUp never arrives (the pointer scrub owns the
            // touch), so it would swallow every later touch. See PointerScrubService.IsMobile.
            if (!_scrub.IsMobile)
            {
                var dragger = new FieldMouseDragger<int>(this);
                dragger.SetDragZone(_label);
            }

            // The finger half. PointerScrubService is what makes this label draggable at all on a
            // phone, and the input window is what a tap on it opens.
            _scrub.RegisterZone(_label, this, title, FieldInputKind.Integer);
        }

        public void Initialize()
        {
            _label.EnableInClassList(BaseField<int>.labelDraggerVariantUssClassName, true);
        }

        public void Dispose()
        {
            _scrub.UnregisterZone(_label);
            _label.EnableInClassList(BaseField<int>.labelDraggerVariantUssClassName, false);
            _frameEdited.Dispose();
        }

        // `startValue` is unread on purpose: deriving sensitivity from it made the field skip frames
        // deeper into a level (FrameScrubMath). Only the framerate counts, read per move.
        public void ApplyInputDeviceDelta(Vector3 delta, DeltaSpeed speed, int startValue)
        {
            var acceleration = UIUtils.Acceleration(speed == DeltaSpeed.Fast, speed == DeltaSpeed.Slow);
            var points = UIUtils.NiceDelta(delta, acceleration);
            var framesPerPoint = FrameScrubMath.FramesPerPoint(_playerService.Framerate);

            var frames = FrameScrubMath.Step(points, framesPerPoint, ref _dragRemainder);
            if (frames == 0) return; // the whole of this move is still in the remainder

            SetFrameDragging(UIUtils.ClampToInt((long)value + frames));
        }

        public void StartDragging()
        {
            _dragRemainder = 0f;
            _isDragging = true;
        }

        public void StopDragging()
        {
            _isDragging = false;
        }

        /// <summary> Mirrors the playhead into the field - display only, see FrameEdited. The frame
        /// is what the field ADDRESSES, the seconds are what it SHOWS; see Apply. </summary>
        public void SetFrameWithoutNotify(int frame, float secondsLevel)
        {
            if (_isDragging) return;
            Apply(frame, secondsLevel);
        }

        private void SetFrameDragging(int frame)
        {
            if (!_isDragging) return;

            // Clamped here, not in Apply: the clock seconds are computed from this number as well, and
            // ToTime refuses a frame outside the level.
            frame = ClampIntoLevel(frame);

            // A drag is a grid move, so the clock it shows is the cell's own instant - the same
            // value the scrub is about to write into PlayData.
            Apply(frame, FrameUtils.ToTime(frame, _playerService.Framerate));
            _frameEdited.OnNext(value);
        }

        // The transport readout ignores the author's time format: it shows time and frame at once. Fixed
        // width, since it is rewritten every playback frame and a growing width drags the toolbar around.

        // `value` is the snapped frame; the TEXT is the level's clock, which playback runs between cells.
        // Spelling the text from `value` froze the readout in 16 ms steps (visible at speed 0.1).
        // Milliseconds, not frames: TimeTextFormatter.FormatMillis.

        private void Apply(int frame, float seconds)
        {
            value = frame;
            _label.text = TimeTextFormatter.FormatMillis(seconds, fixedWidth: true);
        }
    }
}