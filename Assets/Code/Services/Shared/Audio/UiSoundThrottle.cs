using System;

namespace BH.Services.Shared.Audio
{
    // A correctness guard: identical clips started within one frame add up in phase and clip. PER ROLE, not
    // global - a click must never swallow the error that follows it, since their ORDER carries the meaning.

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
