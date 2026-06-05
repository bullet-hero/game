namespace BH.Core.Models
{
    public struct TimeData
    {
        public float Time;
        public float DeltaTime;

        public TimeData(float time, float deltaTime)
        {
            Time = time;
            DeltaTime = deltaTime;
        }

        public static TimeData Create() => new(UnityEngine.Time.time, UnityEngine.Time.deltaTime);
    }
}