using BH.Shared.Utils;
using BHSDK.Models.Components;

namespace Core.Models.Components
{
    public class BlnInstance
    {
        public int Frame;
        public float Time;
        public bool Boolean;
        
        public BlnInstance(Bln bln, int framerate)
        {
            Frame = bln.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Boolean = bln.Boolean;
        }
    }
}