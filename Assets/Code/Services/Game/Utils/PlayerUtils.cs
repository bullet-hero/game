using BH.Core;
using BH.GamePlayer;
using BH.Services.Game.Models;
using Unity.Mathematics;

namespace BH.Services.Game.Utils
{
    public static class PlayerUtils
    {
        public static LevelPlayer.FrameData CreateData(PlayData playData, ref LevelState levelState)
        {
            var time = math.max(playData.timeCounter, 0f);
            return new LevelPlayer.FrameData(time, playData.play, playData.speedModifier, ref levelState.Settings);
        }
    }
}