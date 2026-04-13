using BH.Shared.Utils;
using Core.Models.Groups;

namespace BH.Player
{
    public struct LevelFrameData
    {
        public float Time;
        public int Frame;
        public bool Play;

        public LevelFrameData(float time, bool play, ref SettingsGroup settings)
        {
            Time = time;
            Play = play;
            Frame = FrameUtils.ToFrame(time, settings.Framerate);
        }
    }
}