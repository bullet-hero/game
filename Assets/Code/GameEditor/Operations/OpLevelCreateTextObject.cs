using BH.GameEditor.Base;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations
{
    public class OpLevelCreateTextObject : CreateObjectOperation<TextObject>
    {
        public override string OperationNameKey => "op_game_create-text-object";

        protected override string NewObjectNamePrefix => "Text";

        protected override void UpdateCreatedObject(TextObject obj)
        {
            // Same seed as a shape's and for the same reason (see OpLevelCreateShapeObject), but a
            // different number: a text's Size is the BLOCK its glyphs lay out in, and one cell square
            // holds a single character.
            SizeSeed.Seed(obj, SizeSeed.For(obj, Settings));

            // AND THE BLOCK IS ONLY HALF THE ANSWER, because a size is not a font size: the rect says
            // where the glyphs lay out and this says how big they are, and an empty FontSizes track
            // falls back to TextRules.FontSize_Fallback whatever the block measures. So a new text
            // gets a key that FITS itself into the block instead - which is what an author typing
            // into a rect they just drew means by it, and stays right when they resize the rect
            // afterwards.
            //
            // Auto rather than plain, and its own defaults rather than numbers restated here: the
            // band is TextRules.AutoFontSize_Min/Max_Default, 0 to 1 - no floor at all, so it shrinks
            // as far as the text needs rather than overflowing, and a ceiling equal to
            // FontSize_Fallback, so a text that already fits is drawn exactly as a plain key would
            // draw it. Nothing about this is what OpKeyTextFontSize does on an empty track: that one
            // adds a PLAIN key, deliberately, because an author reaching for a keyframe on a track
            // they emptied is asking for a size rather than for a rule.
            obj.FontSizes.Add(new AutoFontSizeKey { Frame = FrameRules.MinFrame });
        }
    }
}