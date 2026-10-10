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

    // AudioSource.time is never read: it is buffer-quantized (a staircase) and stale right after a write. The
    // position is integrated from AudioSettings.dspTime anchors (dspTime, clipTime, pitch) instead. Why, and
    // the sync loop: Assets/Code/GamePlayer/Providers/CLAUDE.md.

    /// <summary> Per-track sync decision: pure arithmetic over "where the audio clock says the source
    /// is, against where the level clock says it should be". Deliberately knows nothing about
    /// AudioSource - the caller passes the audio clock in - so it can be tested on its own. </summary>
    public struct TrackTimeControl
    {
        // Deliberately NOT a setting, unlike the three in TrackSyncSettings: this is the loop's own
        // gain, and a wrong value makes it oscillate or go blind rather than making it tighter or
        // looser. Nothing a player or an author has a reason to turn.

        // dspTime is buffer-quantized (~21ms vs ~16.7ms frames): the rate correction follows a smoothed
        // drift, while a hard seek reads the RAW one, since a scrub must not be averaged away.
        private const float DriftSmoothing = 0.05f;

        // Absorbs float noise only: a buffer-sized value swallows 1-2 frame scrubs, because each Resolve
        // measures from the previously applied position and small steps never accumulate.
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
                // The play -> pause frame is never a seek: the playhead did advance since the last Resolve,
                // but the source already sits where it was playing.
                if (_wasPlaying) return TrackSyncDecision.OfPitch(1f);

                return math.abs(predictedTime - _appliedTime) > PausedEpsilon
                    ? TrackSyncDecision.OfSeek
                    : TrackSyncDecision.OfPitch(1f);
            }

            // Starting or resuming: there is no anchor to extrapolate from, so the position has to
            // be placed rather than measured.
            if (!_anchored) return TrackSyncDecision.OfSeek;

            var diff = predictedTime - EstimateClipTime(dspTime);

            // Only a scrub or a loop wrap reaches this single huge jump; ordinary drift is far below it.
            // Judged on the RAW difference: a jump averaged first would be a jump missed.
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
