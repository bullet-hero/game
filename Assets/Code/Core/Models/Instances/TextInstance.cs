using BH.SDK.Models.Enum.Text;
using BH.SDK.Models.Objects;
using BH.SDK.Rules;

namespace BH.Core.Models.Instances
{
    public struct TextInstance
    {
        public int FontResourceId; // 4 bytes
        
        public TextObjectDirection Direction;
        public bool WordWrap;
        public TextObjectHorizontalAlignment HorizontalAlignment;
        public TextObjectVerticalAlignment VerticalAlignment;
        public TextObjectOverEdge OverEdge;
        public TextObjectUnderEdge UnderEdge;
        public TextObjectLeadingDistribution LeadingDistribution;
        
        public TextInstance(TextObject textObj)
        {
            // textureId => (user-defined) -3, -2, -1 | 0, 1, 2, 3 (game-defined)
            // textureIndex = textureId >= 0 ? textureId : <count of game-defined textures> - textureId - 1
            // FontResourceId = textObj.FontResourceId >= 0 ? textObj.FontResourceId
                // : settings.FontPresets.Count - textObj.FontResourceId - 1;
            FontResourceId = textObj.FontResourceId;
            
            Direction = textObj.Direction;
            WordWrap = textObj.WordWrap;
            HorizontalAlignment = textObj.HorizontalAlignment;
            VerticalAlignment = textObj.VerticalAlignment;
            OverEdge = textObj.OverEdge;
            UnderEdge = textObj.UnderEdge;
            LeadingDistribution = textObj.LeadingDistribution;
        }
        public TextInstance(int fontResourceId, TextObjectDirection direction, bool wordWrap,
            TextObjectHorizontalAlignment horizontalAlignment, TextObjectVerticalAlignment verticalAlignment,
            TextObjectOverEdge overEdge, TextObjectUnderEdge underEdge, TextObjectLeadingDistribution leadingDistribution)
        {
            FontResourceId = fontResourceId;
            Direction = direction;
            WordWrap = wordWrap;
            HorizontalAlignment = horizontalAlignment;
            VerticalAlignment = verticalAlignment;
            OverEdge = overEdge;
            UnderEdge = underEdge;
            LeadingDistribution = leadingDistribution;
        }
        public TextInstance(int fontResourceId)
        {
            FontResourceId = fontResourceId;
            Direction = TextRules.Direction_Default;
            WordWrap = TextRules.WordWrap_Default;
            HorizontalAlignment = TextRules.HorizontalAlignment_Default;
            VerticalAlignment = TextRules.VerticalAlignment_Default;
            OverEdge = TextRules.OverEdge_Default;
            UnderEdge = TextRules.UnderEdge_Default;
            LeadingDistribution = TextRules.LeadingDistribution_Default;
        }
    }
}