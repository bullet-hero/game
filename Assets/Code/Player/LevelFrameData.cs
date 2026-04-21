using System;
using BH.Shared.Utils;
using Core.Models.Groups;

namespace BH.Player
{
    public struct LevelFrameData : IEquatable<LevelFrameData>
    {
        public float Time;
        public int Frame;
        public float Speed;
        public bool Play;

        public LevelFrameData(float time, bool play, float speed, ref SettingsGroup settings)
        {
            Time = time;
            Frame = FrameUtils.ToFrame(time, settings.Framerate);
            Speed = speed;
            Play = play && speed != 0;
        }
        public LevelFrameData(float time, int frame, bool play, float speed)
        {
            Time = time;
            Frame = frame;
            Speed = speed;
            Play = play && speed != 0;
        }

        public bool Equals(LevelFrameData other)
        {
            return Time.Equals(other.Time)
                   && Frame == other.Frame
                   && Speed.Equals(other.Speed)
                   && Play == other.Play;
        }
        public override bool Equals(object obj) => obj is LevelFrameData other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Time, Frame, Speed, Play);
    }
}