using BH.SDK.Models.Enum.Text;
using BH.SDK.Models.Primitives.Resources;
using Unity.Mathematics;

namespace BH.GamePlayer.Models
{
    public struct TextFrameData
    {
        public float4 Color;
        public float FontSize;
        public FontResourceId FontResourceId;
        
        public bool WordWrap;
        public TextObjectHorizontalAlignment HorizontalAlignment;
        public TextObjectVerticalAlignment VerticalAlignment;
    }
}