using Unity.Mathematics;

namespace BH.Core.Models
{
    // The clock's ease in and out of a respawn, as a testable value. Time is REAL seconds: the ramp drives
    // speedModifier to zero, so measured by that clock it would never arrive. The base speed is captured
    // ONCE.

    /// <summary> The two halves of a checkpoint respawn's slowdown, as a pure state machine over
    /// real seconds. </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public struct CheckpointRamp
    {
        public enum Phase : byte
        {
            /// <summary> No ramp; the clock is whatever the run set it to. </summary>
            None = 0,

            /// <summary> Easing the clock down to a stop, before the seek. </summary>
            SlowingDown = 1,

            /// <summary> Easing the clock back up to the run's own speed, after it. </summary>
            SpeedingUp = 2,
        }

        /// <summary> Which half is running, if either. </summary>
        public Phase Current { get; private set; }

        /// <summary> The speed the run was going at when the ramp started, and the one it returns
        /// to. </summary>
        public float BaseSpeed { get; private set; }

        /// <summary> Real seconds spent in the current half. </summary>
        public float Elapsed { get; private set; }

        /// <summary> Whether either half is running. </summary>
        public readonly bool IsRunning => Current != Phase.None;

        // Re-entering is legal and only the BASE is protected: a second death restarts the slowdown from zero
        // but keeps the base the FIRST one captured.

        /// <summary> Starts the slowdown that precedes a seek. </summary>
        public void BeginSlowdown(float currentSpeed)
        {
            if (!IsRunning) BaseSpeed = currentSpeed;

            Current = Phase.SlowingDown;
            Elapsed = 0f;
        }

        // The button's route into the same ramp: the run is already OVER, playback is stopped and
        // there is nothing left to ease DOWN, so only the second half plays. The caller writes the
        // stopped clock itself - what this owns is the phase, not PlayData.

        /// <summary> Starts the speed-up alone, for a restart that has already stopped the clock.
        /// Keeps a running ramp's base speed, exactly as <see cref="BeginSlowdown"/> does. </summary>
        public void BeginSpeedUp(float currentSpeed)
        {
            if (!IsRunning) BaseSpeed = currentSpeed;

            Current = Phase.SpeedingUp;
            Elapsed = 0f;
        }

        // Respawn is reported on the step that completes the slowdown, exactly once, with the phase already
        // moved on: a step later would seek with the clock running, every step would seek every frame.

        /// <summary> Advances the ramp by <paramref name="deltaSeconds"/> of REAL time.
        /// <paramref name="speedModifier"/> is what the level clock should now be multiplied by;
        /// <paramref name="respawn"/> is true on the one step that finishes the slowdown, which is
        /// where the seek belongs. False when no ramp is running, and then nothing is written.
        /// </summary>
        public bool Step(float deltaSeconds, float rampSeconds, out float speedModifier, out bool respawn)
        {
            speedModifier = 0f;
            respawn = false;

            if (!IsRunning) return false;

            Elapsed += deltaSeconds;
            var t = rampSeconds > 0f ? math.saturate(Elapsed / rampSeconds) : 1f;

            if (Current == Phase.SlowingDown)
            {
                speedModifier = math.lerp(BaseSpeed, 0f, t);
                if (t < 1f) return true;

                respawn = true;
                Current = Phase.SpeedingUp;
                Elapsed = 0f;
                return true;
            }

            speedModifier = math.lerp(0f, BaseSpeed, t);
            if (t < 1f) return true;

            // Written exactly rather than left at the interpolation's own answer: a run has to end
            // up at the speed it was launched at, not within a float of it.
            speedModifier = BaseSpeed;
            Current = Phase.None;
            Elapsed = 0f;
            return true;
        }

        /// <summary> Abandons a ramp and hands back the speed to restore. False when none was
        /// running, and then nothing is written - a level starting or being disposed must not
        /// overwrite a clock nothing had bent. </summary>
        public bool Cancel(out float speedModifier)
        {
            speedModifier = 0f;
            if (!IsRunning) return false;

            speedModifier = BaseSpeed;
            Current = Phase.None;
            Elapsed = 0f;
            return true;
        }
    }
}
