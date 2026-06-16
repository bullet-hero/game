using System;
using BH.Core.Models.Groups;
using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.Core.Models
{
    public struct FrameData : IEquatable<FrameData>
    {
        public float Time;
        public int Frame;
        public float Speed;
        public bool Play;
        public TimeData TimeData;

        public FrameData(float time, bool play, float speed, TimeData timeData, ref SettingsGroup settings)
        {
            Time = time;
            Frame = FrameUtils.ToFrame(time, settings.Framerate);
            Speed = speed;
            Play = play && speed != 0;
            TimeData = timeData;
        }
        public FrameData(float time, bool play, float speed, TimeData timeData)
        {
            Time = time;
            Frame = FrameRules.MinFrame;
            Speed = speed;
            Play = play && speed != 0;
            TimeData = timeData;
        }
        public FrameData(float time, int frame, bool play, float speed, TimeData timeData)
        {
            Time = time;
            Frame = frame;
            Speed = speed;
            Play = play && speed != 0f;
            TimeData = timeData;
        }

        public bool Equals(FrameData other)
        {
            return Time.Equals(other.Time)
                   && Frame == other.Frame
                   && Speed.Equals(other.Speed)
                   && Play == other.Play
                   && TimeData.Equals(other.TimeData);
        }
        public override bool Equals(object obj) => obj is FrameData other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Time, Frame, Speed, Play, TimeData.GetHashCode());
    }
}