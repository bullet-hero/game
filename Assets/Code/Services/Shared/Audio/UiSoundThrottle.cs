using System;

namespace BH.Services.Shared.Audio
{
    // A COMB OF IDENTICAL CLIPS ADDS UP IN PHASE AND CLIPS, which is why this is a correctness
    // guard rather than a polish pass. Several presses can land in one frame with nothing wrong
    // happening - keyboard auto-repeat, a gamepad submit arriving beside the pointer's own click, a
    // history jump applying one operation per frame, a warning logged once per offending object -
    // and the same 4 KB clip started eleven times inside 30 ms is one loud transient, not eleven
    // quiet ones.
    //
    // PER ROLE, NOT GLOBAL, and that is the whole shape: a click must never swallow the error that
    // follows it, because those are the two sounds whose ORDER carries the meaning. Two of the same
    // role inside the window are the same event as far as a listener is concerned.

    /// <summary> Answers whether a role may sound again yet. </summary>
    public sealed class UiSoundThrottle
    {
        /// <summary> How long one role stays quiet after sounding. Long enough to swallow a frame's
        /// worth of repeats, short enough that a deliberate double press is still two sounds. </summary>
        public const float WindowSeconds = 0.05f;

        private readonly float[] _lastPlayed;
        private readonly float _window;

        public UiSoundThrottle(float window = WindowSeconds)
        {
            _window = window;

            // One slot per member, indexed by the enum's own value - the roles are a small dense
            // byte enum, so a dictionary would be a lookup where an index does.
            _lastPlayed = new float[Enum.GetValues(typeof(UiSound)).Length];

            Reset();
        }

        /// <summary> True when this role may sound at that time, and records that it did. </summary>
        public bool TryTake(UiSound sound, float time)
        {
            var index = (int)sound;
            if (index < 0 || index >= _lastPlayed.Length) return false;

            if (time - _lastPlayed[index] < _window) return false;

            _lastPlayed[index] = time;
            return true;
        }

        // Negative infinity rather than 0: at time 0 - the first frame of a session, and every
        // frame of an EditMode test - a zeroed table would refuse every role exactly once.

        /// <summary> Forgets every role, so the next of each sounds immediately. </summary>
        public void Reset()
        {
            for (var i = 0; i < _lastPlayed.Length; i++)
                _lastPlayed[i] = float.NegativeInfinity;
        }
    }
}
