using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using Unity.Mathematics;

namespace BH.GameEditor.Base
{
    // TWO GESTURES SEED A SIZE AND THEY MUST NOT DRIFT. Creating a Shape or a Text writes a size
    // keyframe (CreateObjectOperation.UpdateCreatedObject), and pressing "add a size keyframe" on a
    // track that has none writes what that type would have been created with (OpKeySize). The second
    // used to read BH.Shared.defaults.size, which is the fallback for an EMPTY track and is zero now
    // - it would have inserted a keyframe sizing the object to nothing.
    //
    // The numbers themselves are the AUTHOR's (UserSettings.GameEditor.Creation), not constants
    // here: what a new object measures is a starting point somebody may want different, while what
    // an empty track MEANS is not a preference at all.
    //
    // A THIRD GESTURE SEEDS A SIZE AND CANNOT SHARE ANY OF THIS: the Afterbeat importer, whose
    // objects inherit their scale through Scales and would otherwise arrive with no extent at all
    // (ABObjectImporter.SeedSize). BH.SDK has no references and no engine ones either, so it can see
    // neither this assembly nor float2 nor a ScriptableObject - it names the unit square as
    // ValueRules.DefaultScaX/Y, the SDK's own answer for a ScaKey with nothing authored on it. That
    // one is not a preference either: it is what the source format's own scale of 1 means.
    //
    // What does NOT live here is which types are seeded AT ALL - that is one line in each creation
    // operation's own UpdateCreatedObject, which is the per-type hook that already exists.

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
