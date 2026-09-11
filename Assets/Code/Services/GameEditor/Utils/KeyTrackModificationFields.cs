using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Utils
{
    // Mirrors KeyOperationTypes' own per-track lookup shape, but maps a KeyTrack to the
    // ModificationFields id its corresponding OpKeyXxx/OpKeyXxxValue leaf declares as its
    // ModificationField (see Assets/Code/GameEditor/Operations/Keyframes(Values)/*.cs) - used by
    // LocalTimelineView to check whether a given track currently carries an active per-instance
    // override (see ModificationRecorder.TryFind), without needing to rent a pooled operation
    // instance just to read a constant off it.
    //
    // IT TAKES THE OBJECT NOW, and that is the substantive change rather than a signature tidy.
    // While the address was a JSON key this answered per TRACK, because a path was a field NAME and
    // ShapeObject.Colors and TextObject.Colors are both "c" - the same answer for either object,
    // which the old fixture stated as an invariant. They are two DECLARATIONS and therefore two
    // ids, so the Colour track means a different field depending on what is bound. Everything else
    // is declared on RectObject and answers the same for every object type, as before.

    /// <summary> Which overridable field a timeline track corresponds to, for the object bound to it. </summary>
    public static class KeyTrackModificationFields
    {
        /// <summary> The track's field id, or <c>ModificationFields.None</c> where it has none. </summary>
        public static int Get(KeyTrack track, RectObject obj) => track switch
        {
            KeyTrack.Position => ModificationFields.Positions,
            KeyTrack.Rotation => ModificationFields.Rotations,
            KeyTrack.Scale => ModificationFields.Scales,
            KeyTrack.Size => ModificationFields.Sizes,
            KeyTrack.AnchorMin => ModificationFields.AnchorsMin,
            KeyTrack.AnchorMax => ModificationFields.AnchorsMax,
            KeyTrack.Pivot => ModificationFields.Pivots,
            KeyTrack.FontSize => ModificationFields.FontSizes,
            KeyTrack.Fillment => ModificationFields.Fillments,
            KeyTrack.Appearing => ModificationFields.Appearings,
            KeyTrack.UV => ModificationFields.UVs,
            KeyTrack.Color => ColorOf(obj),
            _ => ModificationFields.None, // Volume/StereoPan (audio) - not RectObject-scoped
        };

        // A Colour track on anything that is neither a shape nor a text has no colour field to
        // address, which is None rather than a guess: the track would not be shown for it anyway,
        // and answering with either id would report an override against a field that object lacks.
        private static int ColorOf(RectObject obj) => obj switch
        {
            ShapeObject => ModificationFields.ShapeColors,
            TextObject => ModificationFields.TextColors,
            _ => ModificationFields.None,
        };
    }
}
