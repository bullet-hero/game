using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Utils
{
    // The auto-bind mode as one predicate (views need GameData and a live panel, so not inside one). It is a
    // MODIFIER of one action - picking a shape - never a state of an object: it asks about the picked value
    // and the preference only, not the current ColliderId or the collision toggle.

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
