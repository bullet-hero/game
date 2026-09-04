using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Utils
{
    // The whole of the auto-bind mode, as one predicate, and it is a file rather than a line inside
    // InspectorShapeView for the reason ShapeMeshGraph's header records: a view here needs GameData
    // and a live panel to construct, so anything decided inside one is unreachable from EditMode.
    //
    // The mode is a MODIFIER of one action - picking a shape - and never a state of an object. So it
    // asks about the picked value and the preference, and about nothing else: not the object's
    // current ColliderId, not whether the collision toggle beside it reads on. An author who wants
    // the hitbox to follow the silhouette wants it to follow from wherever it was.

    /// <summary>
    /// The editor's "collider follows shape" mode, expressed as the one question it answers.
    /// </summary>
    public static class ColliderAutoBind
    {
        // Null is the one shape that never carries over, and it is not an edge case being tidied
        // away: a Null ShapeId beside a real ColliderId IS how an invisible hitbox is authored, so a
        // mode that propagated None would delete the hitbox the author just built around it.

        /// <summary> Whether picking <paramref name="picked"/> as an object's shape should also
        /// write it as that object's collider. </summary>
        public static bool ShouldBind(bool linkEnabled, ShapeId picked) => linkEnabled && picked.IsEnabled();
    }
}
