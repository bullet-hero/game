using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Utils
{
    // Maps a KeyTrack to the ModificationFields id its OpKeyXxx(Value) leaf declares, without renting an
    // operation. It takes the OBJECT: ShapeObject.Colors and TextObject.Colors are two declarations and two
    // ids, so the Colour track means a different field per bound type.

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
