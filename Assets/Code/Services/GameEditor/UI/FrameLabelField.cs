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

        // THE LEVEL'S OWN END IS A CEILING ON THIS FIELD, and it has to be applied here rather than
        // by whoever reads FrameEdited: a drag walks the field's own value forward move by move, so
        // a stroke that ran past the end would go on accumulating out there and need dragging all
        // the way back before the playhead moved again. PlayerService is the authority - the field
        // is the transport's, not a timeline's, so a prefab's own length never enters.
        //
        // A degenerate duration - shorter than a single frame - yields a last frame below the first,
        // and then there is no ceiling to apply; the floor still holds.
        private int ClampIntoLevel(int frame)
        {
            frame = FrameUtils.ClampFrame(frame);

            var lastFrame = FrameRules.LastFrameOf(_playerService.FrameDuration);
            return lastFrame < FrameRules.MinFrame ? frame : Mathf.Min(frame, lastFrame);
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

            // CLAMPED HERE AND NOT INSIDE Apply, because the clock is read from this number too.
            // Apply's own `value = frame` clamps what the field ADDRESSES, but the seconds handed
            // alongside it were still computed from the raw one - and a raw frame outside the level
            // is not a frame at all, so ToTime refused it outright. The readout also showed the
            // overshoot for a moment before the clamp pulled it back.
            frame = ClampIntoLevel(frame);

            // A drag is a grid move, so the clock it shows is the cell's own instant - the same
            // value the scrub is about to write into PlayData.
            Apply(frame, FrameUtils.ToTime(frame, _playerService.Framerate));
            _frameEdited.OnNext(value);
        }

        // THE TRANSPORT'S READOUT IGNORES THE AUTHOR'S TIME FORMAT, deliberately and always. It is
        // the one place in the editor that has to answer "where am I" with no ambiguity left: the
        // time to hear it against and the frame to address it by, at once. Every other readout is
        // attached to a ruler and follows that ruler's language; this one is attached to nothing.
        //
        // Fixed width for the second reason: it is rewritten on every frame of playback, and a field
        // that changes width as the number grows drags the whole toolbar around with it.

        // THE FIELD ADDRESSES A CELL AND SHOWS A CLOCK, and holding those apart is the whole point.
        // `value` is the frame - what a drag moves, what FrameEdited reports, what everything
        // downstream addresses - and it stays snapped to the grid. The TEXT is the level's own
        // clock, which is not on the grid: a scrub puts it exactly on a cell's instant, playback
        // runs it continuously through them. Spelling the text from `value` instead froze the
        // readout into 16 ms steps and hid the fact that playback is continuous - most visible at
        // speed 0.1, where the number visibly hopped the grid.
        //
        // See TimeTextFormatter.FormatMillis for why the sub-second field is milliseconds and not
        // frames.

        private void Apply(int frame, float seconds)
        {
            value = frame;
            _label.text = TimeTextFormatter.FormatMillis(seconds, fixedWidth: true);
        }
    }
}