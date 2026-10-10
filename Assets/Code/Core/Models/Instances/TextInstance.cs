using BH.SDK.Models.Enums.Text;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;

namespace BH.Core.Models.Instances
{
    // Non-keyframed per-object text config, unmanaged for BuildInstancesJob. The appearing mask rides with
    // the text in TextsGroup; fill direction and appearing mode are KEYFRAMES, resolved per frame from the
    // track.

    public struct TextInstance
    {
        public FontResourceId FontResourceId;

        public bool WordWrap;
        public TextObjectHorizontalAlignment HorizontalAlignment;
        public TextObjectVerticalAlignment VerticalAlignment;

        public TextInstance(TextObject textObj)
        {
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
