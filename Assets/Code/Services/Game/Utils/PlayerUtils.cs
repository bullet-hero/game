using BH.Player;
using Core;

namespace BH.Services.Game.Utils
{
    public static class PlayerUtils
    {
        public static LevelPlayer.FrameData CreateData(LevelPlayerData data, ref LevelState levelState)
        {
            return new LevelPlayer.FrameData(data.timeCounter, data.play, data.speedModifier, ref levelState.Settings);
        }
    }
}