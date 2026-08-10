using Unity.Mathematics;

namespace BH.GamePlayer.Models.Audio
{
    /// <summary> What AudioProvider should do with one source this frame: jump it to the predicted
    /// position, and/or nudge its rate so it drifts back on its own. </summary>
    public struct TrackSyncDecision
    {
        /// <summary> Write the predicted position straight into the source. Audible as a click when
        /// it happens mid-playback, which is why the pitch nudge exists at all. </summary>
        public bool Seek;

        /// <summary> Multiplier on top of the source's own base pitch, 1 when nothing is wrong. </summary>
        public float PitchScale;

        public static TrackSyncDecision OfSeek => new() { Seek = true, PitchScale = 1f };
        public static TrackSyncDecision OfPitch(float pitchScale) => new() { Seek = false, PitchScale = pitchScale };
    }

    /// <summary> The player-facing half of the sync loop, straight off AudioGraphicsSettings - see
    /// there for what each one means and to AudioRules for their bounds. Passed as one value rather
    /// than three parameters because they only describe anything together. </summary>
    public readonly struct TrackSyncSettings
    {
        public readonly float ResyncJumpTime;
        public readonly float DeadZone;
        public readonly float MaxPitchCorrection;

        public TrackSyncSettings(float resyncJumpTime, float deadZone, float maxPitchCorrection)
        {
            ResyncJumpTime = resyncJumpTime;
            DeadZone = deadZone;
            MaxPitchCorrection = maxPitchCorrection;
        }
    }

    // AudioSource.time is NOT usable as a playback position here, and two rewrites went wrong before
    // that was clear. It only updates once per audio buffer (~21ms), and what it reports is the
    // START of that buffer rather than where the clip actually is - so read once per game frame it
    // is a staircase, sitting still for a frame and then jumping by a whole buffer, offset from the
    // truth by up to one more. Compared against a smooth game clock that produces a sawtooth error
    // of buffer size, which periodically crosses any threshold and triggers a hard re-seek - heard
    // as the audio stuttering/repeating every few frames. Writing it is no better: the write lands
    // on the audio thread's own schedule, so reading it straight back is stale.
    //
    // So the source is never read. The audio clock (AudioSettings.dspTime) is exact and is the same
    // clock playback actually advances on, so where the source is can simply be integrated from it:
    // anchor (dspTime, clipTime, pitch) at every known-good position and extrapolate. Drift measured
    // against that is smooth, which is what makes a gentle rate correction possible at all and
    // leaves a hard seek for real discontinuities (a scrub, a loop wrap, a clip swap).

    /// <summary> Per-track sync decision: pure arithmetic over "where the audio clock says the source
    /// is, against where the level clock says it should be". Deliberately knows nothing about
    /// AudioSource - the caller passes the audio clock in - so it can be tested on its own. </summary>
    public struct TrackTimeControl
    {
        // Deliberately NOT a setting, unlike the three in TrackSyncSettings: this is the loop's own
        // gain, and a wrong value makes it oscillate or go blind rather than making it tighter or
        // looser. Nothing a player or an author has a reason to turn.

        // dspTime advances once per audio buffer (~21ms) while game frames are ~16.7ms, so the raw
        // difference carries a sawtooth of one buffer no matter how well the two clocks agree.
        // Feeding that straight into the rate correction would wobble the pitch at frame rate, which
        // is its own audible artifact - so the correction follows a smoothed value while a hard seek
        // still reacts to the raw one, because a scrub must not be averaged away.
        private const float DriftSmoothing = 0.05f;

        // Only meant to absorb float noise, NOT to filter out small moves. It used to be an audio
        // buffer's worth (0.02s), which silently swallowed every one- or two-frame scrub: the
        // applied position is refreshed each Resolve, so consecutive small steps are each measured
        // from the previous one and never accumulate past a threshold.
        private const float PausedEpsilon = 1e-4f;

        private double _anchorDspTime;
        private float _anchorClipTime;
        private float _anchorPitch;
        private bool _anchored;

        private float _appliedTime;
        private float _smoothedDrift;
        private bool _forceSeek;
        private bool _wasPlaying;

        /// <summary> Demand an unconditional seek next Resolve - the source's position is known to
        /// mean nothing (clip swapped, track re-entered its window, pool slot changed track). </summary>
        public void RequestSeek() => _forceSeek = true;

        /// <summary> Where the source must be by now, integrated from the audio clock. </summary>
        public readonly float EstimateClipTime(double dspTime) =>
            _anchorClipTime + (float)(dspTime - _anchorDspTime) * _anchorPitch;

        public TrackSyncDecision Resolve(double dspTime, float predictedTime, bool play, float basePitch,
            in TrackSyncSettings settings)
        {
            var decision = ResolveImpl(dspTime, predictedTime, play, basePitch, settings);

            if (play)
            {
                // Re-anchored every frame, so a pitch change is folded in rather than accumulating
                // as error: from here on the source runs at the rate we are about to set it to.
                _anchorClipTime = decision.Seek ? predictedTime : EstimateClipTime(dspTime);
                _anchorDspTime = dspTime;
                _anchorPitch = basePitch * decision.PitchScale;
                _anchored = true;
            }
            else
            {
                // A paused source doesn't advance with the audio clock, and a scrub burst moves it
                // somewhere we never asked for - either way the anchor is worthless, and resuming
                // re-places the position explicitly.
                _anchored = false;
            }

            // A seek lands exactly on target, so whatever the loop had accumulated no longer
            // describes anything.
            if (decision.Seek || !play) _smoothedDrift = 0f;

            _appliedTime = predictedTime;
            _forceSeek = false;
            _wasPlaying = play;
            return decision;
        }

        private TrackSyncDecision ResolveImpl(double dspTime, float predictedTime, bool play,
            float basePitch, in TrackSyncSettings settings)
        {
            if (_forceSeek) return TrackSyncDecision.OfSeek;

            // Paused: compare against what WE last wrote, not against any clock. Nothing is moving,
            // so the only thing that can change the position is the author dragging the playhead -
            // and a one-frame drag is exactly what has to stay audible.
            if (!play)
            {
                // The play -> pause frame is never a seek. The playhead did advance since the last
                // Resolve, and at a high speed or a low framerate that advance can be bigger than
                // the epsilon below - which is what used to make every pause fire a scrub burst.
                // Nothing has to move here: the source is already sitting where it was playing.
                if (_wasPlaying) return TrackSyncDecision.OfPitch(1f);

                return math.abs(predictedTime - _appliedTime) > PausedEpsilon
                    ? TrackSyncDecision.OfSeek
                    : TrackSyncDecision.OfPitch(1f);
            }

            // Starting or resuming: there is no anchor to extrapolate from, so the position has to
            // be placed rather than measured.
            if (!_anchored) return TrackSyncDecision.OfSeek;

            var diff = predictedTime - EstimateClipTime(dspTime);

            // A scrub or a loop wrap lands here as a single huge jump, which is the only thing that
            // should ever cost a hard seek during playback - ordinary drift is far too small to
            // reach this, now that it is measured against the audio clock instead of a staircase.
            // Judged on the RAW difference: a jump that got averaged first would be a jump missed.
            if (math.abs(diff) > settings.ResyncJumpTime) return TrackSyncDecision.OfSeek;

            _smoothedDrift += (diff - _smoothedDrift) * DriftSmoothing;
            if (math.abs(_smoothedDrift) <= settings.DeadZone) return TrackSyncDecision.OfPitch(1f);

            // Signed by the base pitch: playing backwards, the clip position DECREASES over time, so
            // "catch up forwards" means a smaller magnitude, not a larger one.
            var correction = math.clamp(_smoothedDrift / settings.ResyncJumpTime, -1f, 1f)
                             * settings.MaxPitchCorrection;
            return TrackSyncDecision.OfPitch(1f + math.sign(basePitch) * correction);
        }
    }
}
