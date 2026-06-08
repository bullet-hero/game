using System;

namespace BH.Core.Models
{
    public struct TimeData : IEquatable<TimeData>
    {
        public float Time;
        public float DeltaTime;

        public TimeData(float time, float deltaTime)
        {
            Time = time;
            DeltaTime = deltaTime;
        }
        public void Update(float deltaTime)
        {
            Time += deltaTime;
            DeltaTime = deltaTime;
        }
        public void Reset()
        {
            Time = 0f;
            DeltaTime = 0f;
        }
        
        public static TimeData Global => new(UnityEngine.Time.time, UnityEngine.Time.deltaTime);
        public static TimeData Default => new();

        public bool Equals(TimeData other)
        {
            return Time.Equals(other.Time)
                   && DeltaTime.Equals(other.DeltaTime);
        }
        public override bool Equals(object obj) => obj is TimeData other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Time, DeltaTime);
    }
}