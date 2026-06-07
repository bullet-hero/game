using System.Runtime.CompilerServices;
using BH.Core;
using BH.Core.Models;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.Services.Game.Models;
using Unity.Mathematics;

namespace BH.Services.Game.Utils
{
    public static class PlayerUtils
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FrameData CreateData(PlayData playData, ref LevelState levelState)
        {
            var time = math.max(playData.timeCounter, 0f);
            return new FrameData(time, playData.play, playData.speedModifier, ref levelState.Settings);
        }
    }
}