using BH.Core;
using BH.Player;
using BH.Services.Game.Models;

namespace BH.Services.Game.Utils
{
    public static class PlayerUtils
    {
        public static LevelPlayer.FrameData CreateData(PlayData playData, ref LevelState levelState)
        {
            return new LevelPlayer.FrameData(playData.timeCounter, playData.play, playData.speedModifier, ref levelState.Settings);
        }
    }
}