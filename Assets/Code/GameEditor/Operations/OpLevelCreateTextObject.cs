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

            // A size is not a font size: an empty FontSizes track falls back to TextRules.FontSize_Fallback,
            // so a new text gets an AUTO key (band TextRules.AutoFontSize_Min/Max_Default) that fits it to
            // the block. OpKeyTextFontSize on an empty track adds a PLAIN key on purpose.
            obj.FontSizes.Add(new AutoFontSizeKey { Frame = FrameRules.MinFrame });
        }
    }
}