using BH.Core.Models;

namespace BH.Core.Utils
{
    public static class TimeUtils
    {
        public static TimeData Data { get; private set; }

        public static void Update()
        {
            Data = TimeData.Create();
        }
    }
}