using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using Unity.Mathematics;

namespace BH.GameEditor.Base
{
    // Both gestures that seed a size must not drift: CreateObjectOperation.UpdateCreatedObject and OpKeySize
    // (defaults.size is ZERO, the fallback of an EMPTY track). The numbers are the author's
    // (UserSettings.GameEditor.Creation); which types are seeded is one line in each UpdateCreatedObject.

    /// <summary> The size written onto an object when one has to be authored rather than inherited. </summary>
    public static class SizeSeed
    {
        /// <summary> What this object would have been created with - a text's block is not a shape's
        /// square, and an "add a size keyframe" on an empty track owes the author the same answer its
        /// creation would have given. Anything else is a group node and gets the shape's. </summary>
        public static float2 For(RectObject obj, GameEditorSettings settings)
        {
            var creation = settings.Creation;
            return obj is TextObject
                ? new float2(creation.TextSizeX, creation.TextSizeY)
                : new float2(creation.ShapeSizeX, creation.ShapeSizeY);
        }

        /// <summary> Writes <paramref name="size"/> as the object's first size keyframe, on its own
        /// first LOCAL frame - keyframes are stored local to the span, and one of them holds for the
        /// whole of an object's life. </summary>
        public static void Seed(RectObject obj, float2 size)
            => obj.Sizes.Add(new ScaKey(new Vector2Value(size.x, size.y), FrameRules.MinFrame));
    }
}
