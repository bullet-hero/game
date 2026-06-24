using BH.SDK.Models.Enum.Text;
using Unity.Mathematics;

namespace BH.GamePlayer.Models
{
    public struct TextFrameData
    {
        public float4 Color;
        public float FontSize;
        public int FontResourceId;
        
        public bool WordWrap;
        public TextObjectHorizontalAlignment HorizontalAlignment;
        public TextObjectVerticalAlignment VerticalAlignment;
    }
}