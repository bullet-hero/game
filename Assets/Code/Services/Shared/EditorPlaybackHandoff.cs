namespace BH.Services.Shared
{
    // Playback state is ROOT state and survives a scope swap, but the Editor -> Game -> Editor round trip
    // skips InitLevel, leaving the playhead and speed (an EDITOR SESSION's) at what the run ended on. This
    // names them once. Values, not a PlayData (Services.Root's). Docs/Architecture/GAME_STATE.md

    /// <summary> The editor's own playback state, captured when it leaves for a test run. </summary>
    public readonly struct EditorPlaybackHandoff
    {
        /// <summary> False for <c>default</c>, which is what "no round trip is in flight" reads as. </summary>
        public bool Captured { get; }

        /// <summary> The editor's playhead, in seconds. </summary>
        public float TimeLevel { get; }

        /// <summary> The editor's own speed field - never the run's. </summary>
        public float SpeedModifier { get; }

        private EditorPlaybackHandoff(float timeLevel, float speedModifier)
        {
            Captured = true;
            TimeLevel = timeLevel;
            SpeedModifier = speedModifier;
        }

        public static EditorPlaybackHandoff Capture(float timeLevel, float speedModifier)
            => new(timeLevel, speedModifier);

        // THE UNCAPTURED ANSWER IS A LEVEL AT ITS START AT NORMAL SPEED, not the caller's held values (a
        // CheckpointService slowdown ramp left mid-fall has speedModifier zero).

        /// <summary> What the editor should come back to - the captured pair, or the defaults. </summary>
        public void Resolve(out float timeLevel, out float speedModifier)
        {
            timeLevel = Captured ? TimeLevel : 0f;
            speedModifier = Captured ? SpeedModifier : 1f;
        }
    }
}
