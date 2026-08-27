using BH.Core.Models;

namespace BH.GamePlayer.Bots.Reflex.Models
{
    /// <summary>
    /// Everything about WHEN the tick is, which is what decides whether the cached ring still answers.
    /// </summary>
    public readonly struct ReflexTickContext
    {
        /// <summary> Level frame the playhead is on. Valid while paused too - the bot keeps playing
        /// when the level is frozen, so nothing here may gate on FrameData.Play. </summary>
        public readonly int Frame;

        /// <summary> Playback rate, signed. Zero is the frozen mode, not a missing value. </summary>
        public readonly float Speed;

        public readonly int Framerate;
        public readonly int FrameDuration;
        public readonly uint Seed;

        /// <summary> Bumped by the host when the level's content changed under a still playhead. </summary>
        public readonly int LevelVersion;

        /// <summary> The inframe clock, which is what the avatar actually integrates against. </summary>
        public readonly TimeData Time;

        public ReflexTickContext(int frame, float speed, int framerate, int frameDuration, uint seed,
            int levelVersion, TimeData time)
        {
            Frame = frame;
            Speed = speed;
            Framerate = framerate;
            FrameDuration = frameDuration;
            Seed = seed;
            LevelVersion = levelVersion;
            Time = time;
        }
    }
}
