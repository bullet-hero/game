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
            set => Frame.Value = FrameUtils.ClampFrame(value);
        }

        public readonly ReactiveProperty<int> Frame = new(FrameRules.MinFrame);

        private readonly Subject<int> _frameEdited = new();

        // Frame itself changes in BOTH directions - the author dragging the label, and the playhead
        // being mirrored into it every Tick. A listener that writes the clock back must only ever see
        // the first, since a frame number is a SNAPPED time: writing it back costs whatever the clock
        // had accumulated past that frame's own start, ~11% of real time at 60fps, which desynced
        // audio from the level (see TimeArrowDrawer.SetFrameWithoutNotify for the same trap).

        /// <summary> Fires only when the AUTHOR moved this field, never when it is following the
        /// playhead. Subscribe to this, not to Frame, to drive playback. </summary>
        public IObservable<int> FrameEdited => _frameEdited;

        public FrameLabelField(Label label, PlayerService playerService, PointerScrubService scrub,
            string title)
        {
            _label = label;
            _playerService = playerService;
            _scrub = scrub;

            // THE MOUSE HALF, AND ONLY WHERE THERE IS A MOUSE. Installing it on a phone is not
            // merely redundant: UI Toolkit sends compatibility mouse events for the primary touch,
            // so the dragger starts a drag from a finger, takes the mouse capture - and then never
            // receives the MouseUp that would end it, because this label's own scrub captures the
            // POINTER and compatibility events stop with it. Left holding the capture with
            // `dragging` still true, it swallowed every later touch on the screen and scrubbed the
            // level from the frame it had remembered. See PointerScrubService.IsMobile.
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

        // `startValue` is deliberately unread. Every other numeric field here derives its
        // sensitivity from it (UIUtils.CalculateIntDragSensitivity), and that is exactly what made
        // this field skip frames deeper into a level - FrameScrubMath's header has the numbers. The
        // framerate is the only input now, and it is read per move so a level loaded under an open
        // editor is picked up with nothing to push.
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

        /// <summary> Mirrors the playhead into the field - display only, see FrameEdited. </summary>
        public void SetFrameWithoutNotify(int frame)
        {
            if (_isDragging) return;
            Apply(frame);
        }

        private void SetFrameDragging(int frame)
        {
            if (!_isDragging) return;
            Apply(frame);
            _frameEdited.OnNext(value);
        }

        // THE TRANSPORT'S READOUT IGNORES THE AUTHOR'S TIME FORMAT, deliberately and always. It is
        // the one place in the editor that has to answer "where am I" with no ambiguity left: the
        // time to hear it against and the frame to address it by, at once. Every other readout is
        // attached to a ruler and follows that ruler's language; this one is attached to nothing.
        //
        // Fixed width for the second reason: it is rewritten on every frame of playback, and a field
        // that changes width as the number grows drags the whole toolbar around with it.

        private void Apply(int frame)
        {
            value = frame;
            _label.text = TimeTextFormatter.Format(value, _playerService.Framerate,
                TimelineTimeFormat.TimecodeFrames, 1, fixedWidth: true);
        }
    }
}