using BHSDK.Models.Components;

namespace Core.Models.Components
{
    public class BlnInstance
    {
        public int Frame;
        public bool Boolean;
        
        public BlnInstance(Bln bln)
        {
            Frame = bln.Frame;
            Boolean = bln.Boolean;
        }
    }
}