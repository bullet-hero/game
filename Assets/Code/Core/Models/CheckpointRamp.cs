using Unity.Mathematics;

namespace BH.Core.Models
{
    // THE CLOCK'S EASE IN AND OUT OF A RESPAWN, AS A VALUE. It was three fields and four branches
    // inside `Services.Game`'s CheckpointService, which is the one screen assembly whose only test
    // project is the PlayMode bot corpus - so the single piece of arithmetic in the whole feature
    // was the one piece nothing could exercise. What is left up there is wiring: read the clock,
    // write the clock, seek, restore a life count.
    //
    // TIME IS REAL SECONDS, AND THAT IS THE WHOLE REASON THIS IS NOT MEASURED BY THE LEVEL CLOCK.
    // The ramp is a transition between two states OF that clock - it drives `speedModifier` down to
    // zero and back - so a ramp measured by the thing it is slowing down would take longer the
    // further it got and never arrive. The caller passes `Time.deltaTime`.
    //
    // THE BASE SPEED IS CAPTURED ONCE PER SEQUENCE, NOT PER HALF. A second death inside a ramp
    // re-enters the slowdown but keeps the speed the first one captured; reading the live clock
    // again would take whatever fraction the ramp had reached as the run's own, and the level would
    // stay permanently slower than it was launched at.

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

        // RE-ENTERING IS LEGAL AND ONLY THE BASE IS PROTECTED. A second death inside a ramp starts
        // the slowdown again from zero - the player died, and the clock has to go back down - but it
        // keeps the base the FIRST one captured, or the run would return to whatever fraction of its
        // speed the ramp had reached and stay there.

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

        // RESPAWN IS REPORTED ON THE STEP THAT COMPLETES THE SLOWDOWN, exactly once, and the phase
        // has already moved on by the time the caller sees it. Reporting it a step later would seek
        // while the clock had already begun running again, and reporting it every step of a
        // completed ramp would seek every frame.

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
