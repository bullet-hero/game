namespace BH.Services.Shared
{
    // PLAYBACK STATE IS ROOT STATE AND SURVIVES A SCOPE SWAP, which is exactly why the Editor ->
    // Game -> Editor round trip needs this. PlayData is built by PlayerService.InitLevel, and the
    // round trip skips that call on both crossings (see GameData.IsEditorRoundTrip) - so the two
    // fields an EDITOR SESSION owns rather than the run, the playhead and the speed the author's
    // own control writes, are left carrying whatever the run ended on. This names them once, and
    // is the only thing allowed to answer "what did the editor have before Play".
    //
    // VALUES RATHER THAN A PlayData, and the type lives here rather than beside it: PlayData is
    // Services.Root's and Services.Shared does not reference that assembly (the arrow runs the
    // other way). PlayerService sees both and does the two assignments.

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

        // THE UNCAPTURED ANSWER IS A LEVEL AT ITS START AT NORMAL SPEED, not whatever the caller
        // already held. A session arriving without a snapshot is one nothing captured for - and
        // handing it back the run's own numbers is the defect this type exists to close, most
        // visibly a CheckpointService slowdown ramp left mid-fall, whose speedModifier is zero.

        /// <summary> What the editor should come back to - the captured pair, or the defaults. </summary>
        public void Resolve(out float timeLevel, out float speedModifier)
        {
            timeLevel = Captured ? TimeLevel : 0f;
            speedModifier = Captured ? SpeedModifier : 1f;
        }
    }
}
