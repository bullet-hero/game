using BH.SDK.Models.Enum.Text;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Player.Models
{
    public struct TextFrameData
    {
        public float4 Color;
        public float2 Size;
        public float FontSize;
        public int FontResourceId;
        
        public TextObjectDirection Direction;
        public bool WordWrap;
        public TextObjectHorizontalAlignment HorizontalAlignment;
        public TextObjectVerticalAlignment VerticalAlignment;
        public TextObjectOverEdge OverEdge;
        public TextObjectUnderEdge UnderEdge;
        public TextObjectLeadingDistribution LeadingDistribution;
    }
}