using System.Runtime.CompilerServices;
using BH.Core;
using BH.Core.Models;
using BH.Services.Root.Models;
using Unity.Mathematics;

namespace BH.Services.Root.Utils
{
    public static class PlayerUtils
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FrameData CreateData(PlayData playData, TimeData timeData, ref LevelState levelState)
        {
            var time = math.max(playData.timeLevel, 0f);
            return new FrameData(time, playData.playLevel, playData.speedModifier, timeData, ref levelState.Settings);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FrameData CreateData(PlayData playData, TimeData timeData)
        {
            var time = math.max(playData.timeLevel, 0f);
            return new FrameData(time, playData.playLevel, playData.speedModifier, timeData);
        }
    }
}