using BH.SDK.Models.Enum.Text;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;

namespace BH.Core.Models.Instances
{
    // Non-keyframed per-object text config, unmanaged so BuildInstancesJob can read it.
    //
    // Two text settings are NOT here. The appearing mask is a string, so it rides with the text
    // itself in Core's TextRegistry. The fill direction and appearing mode live on their own
    // KEYFRAMES rather than on the object, the way Ease does - so they are resolved per frame out of
    // the track, not read from here.

    public struct TextInstance
    {
        public FontResourceId FontResourceId; // 4 bytes

        public bool WordWrap;
        public TextObjectHorizontalAlignment HorizontalAlignment;
        public TextObjectVerticalAlignment VerticalAlignment;

        public TextInstance(TextObject textObj)
        {
            // textureId => (user-defined) -3, -2, -1 | 0, 1, 2, 3 (game-defined)
            // textureIndex = textureId >= 0 ? textureId : <count of game-defined textures> - textureId - 1
            // FontResourceId = textObj.FontResourceId >= 0 ? textObj.FontResourceId
            // : settings.FontPresets.Count - textObj.FontResourceId - 1;
            FontResourceId = textObj.FontResourceId;

            WordWrap = textObj.WordWrap;
            HorizontalAlignment = textObj.HorizontalAlignment;
            VerticalAlignment = textObj.VerticalAlignment;
        }
        public TextInstance(FontResourceId fontResourceId, bool wordWrap,
            TextObjectHorizontalAlignment horizontalAlignment, TextObjectVerticalAlignment verticalAlignment)
        {
            FontResourceId = fontResourceId;
            WordWrap = wordWrap;
            HorizontalAlignment = horizontalAlignment;
            VerticalAlignment = verticalAlignment;
        }
        public TextInstance(FontResourceId fontResourceId)
        {
            FontResourceId = fontResourceId;
            WordWrap = TextRules.WordWrap_Default;
            HorizontalAlignment = TextRules.HorizontalAlignment_Default;
            VerticalAlignment = TextRules.VerticalAlignment_Default;
        }
    }
}
