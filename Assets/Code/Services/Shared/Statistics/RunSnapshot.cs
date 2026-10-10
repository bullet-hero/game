using BH.SDK.Models.Primitives;
using BH.SDK.Models.Statistics;
using BH.SDK.Rules;

namespace BH.Services.Shared.Statistics
{
    // One struct for the result screen and the store, so they cannot disagree about the run. BestFrame is
    // the FURTHEST frame reached, not the last: checkpoints rewind the playhead, so progress would fall.

    /// <summary> Everything one run produced. </summary>
    public readonly struct RunSnapshot
    {
        public readonly LevelId LevelId;
        public readonly RunProfile Profile;
        public readonly RunOutcome Outcome;

        /// <summary> The furthest frame the run reached. </summary>
        public readonly int BestFrame;

        /// <summary> That frame as a fraction of the level, 0 to 1. </summary>
        public readonly float BestProgress;

        public readonly int Hits;
        public readonly int Deaths;
        public readonly int Dashes;
        public readonly int CheckpointRestarts;

        /// <summary> Lives remaining when the run closed. </summary>
        public readonly int LivesLeft;

        /// <summary> The longest stretch of frames survived without taking a hit. </summary>
        public readonly int LongestCleanFrames;

        /// <summary> Wall-clock seconds the run took. </summary>
        public readonly double RealSeconds;

        /// <summary> Frames simulated, which is not the same as the frames reached: a run that
        /// rewinds plays some of the level more than once. </summary>
        public readonly long FramesSimulated;

        /// <summary> World units the avatar travelled. </summary>
        public readonly double DistanceMoved;

        /// <summary> The seed the run resolved to. </summary>
        public readonly int Seed;

        /// <summary> The level length the run was measured against, so a consumer can bucket the
        /// progress without asking the level again. </summary>
        public readonly int FrameDuration;

        public RunSnapshot(LevelId levelId, in RunProfile profile, RunOutcome outcome,
            int bestFrame, float bestProgress, int hits, int deaths, int dashes,
            int checkpointRestarts, int livesLeft, int longestCleanFrames, double realSeconds,
            long framesSimulated, double distanceMoved, int seed, int frameDuration)
        {
            LevelId = levelId;
            Profile = profile;
            Outcome = outcome;
            BestFrame = bestFrame;
            BestProgress = bestProgress;
            Hits = hits;
            Deaths = deaths;
            Dashes = dashes;
            CheckpointRestarts = checkpointRestarts;
            LivesLeft = livesLeft;
            LongestCleanFrames = longestCleanFrames;
            RealSeconds = realSeconds;
            FramesSimulated = framesSimulated;
            DistanceMoved = distanceMoved;
            Seed = seed;
            FrameDuration = frameDuration;
        }

        /// <summary> Whether this snapshot describes a real run rather than a default value. </summary>
        public bool HasValue => Outcome.IsClosed() || BestFrame > FrameRules.NoFrame || RealSeconds > 0.0;
    }
}
