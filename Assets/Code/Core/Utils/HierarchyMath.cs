using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;

namespace BH.Core.Utils
{
    // THE MATH ITSELF MOVED INTO THE SDK, to BH.SDK.Utils.ObjectDepthUtils, and its header is where
    // the reasoning now lives. What forced the move: the load-time prefab expansion
    // (PrefabVirtualizationUtils) has to refuse the same chains the editor refuses, it is SDK code,
    // and the SDK cannot reference Core. Two copies of a cap is exactly the drift this project
    // spends its rules avoiding.
    //
    // This stays as a facade rather than being deleted for two reasons, neither cosmetic: it is the
    // name every edit-time caller already reads (reparenting, packing, materializing), and it is
    // where the IL2CPP options belong - the SDK assembly is noEngineReferences and cannot express
    // them. Nothing here may grow a body of its own; a new rule goes into the SDK class.

    /// <summary> Parent-chain depth math over an IObjectScope, as the edit-time callers name it.
    /// Every member forwards to <see cref="ObjectDepthUtils"/>. </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class HierarchyMath
    {
        /// <summary> How many objects lie on the chain from this one up to the scope root, itself
        /// included: 0 for Null, 1 for a root-level object. Returns -1 when the chain is longer than
        /// LevelRules.MaxObjectDepth, which a cycle also reads as - both are refusals for every
        /// caller here. </summary>
        public static int GetDepth(IObjectScope scope, ObjectId id)
            => ObjectDepthUtils.GetDepth(scope, id);

        /// <summary> Longest chain of descendants below an object: 0 when it has no children. Walks
        /// every object's parent chain rather than maintaining a child index, which nothing else in
        /// the project needs - fine for a one-off author action, not for a per-frame path. </summary>
        public static int GetSubtreeHeight(IObjectScope scope, ObjectId id)
            => ObjectDepthUtils.GetSubtreeHeight(scope, id);

        /// <summary> How many steps up from an object its given ancestor sits, or 0 when that
        /// ancestor is not on its chain at all. </summary>
        public static int GetDistanceToAncestor(IObjectScope scope, ObjectId id, ObjectId ancestorId)
            => ObjectDepthUtils.GetDistanceToAncestor(scope, id, ancestorId);

        /// <summary> Whether moving an object (with everything under it) onto a new parent would
        /// push some chain past the cap. The moved subtree's HEIGHT is what usually breaches it, not
        /// the moved object alone. </summary>
        public static bool WouldExceedDepth(IObjectScope scope, ObjectId movedId, ObjectId newParentId)
            => ObjectDepthUtils.WouldExceedDepth(scope, movedId, newParentId);

        /// <summary> Whether parenting a subtree of this height under this parent would push a chain
        /// past the cap. `movedSubtreeHeight` is GetSubtreeHeight of the object being moved - measure
        /// it once when the same subtree is asked about against many candidate parents. </summary>
        public static bool WouldExceedDepth(IObjectScope scope, ObjectId newParentId, int movedSubtreeHeight)
            => ObjectDepthUtils.WouldExceedDepth(scope, newParentId, movedSubtreeHeight);

        /// <summary> Deepest chain inside a prefab template, measured from its own root: 0 when
        /// every object in it sits at the template's top level. </summary>
        public static int GetTemplateDepth(Prefab template)
            => ObjectDepthUtils.GetTemplateDepth(template);

        /// <summary> Whether materializing a template under a placement would push some chain past
        /// the cap: the placement's own depth, the level the copies sit at under it, and the
        /// template's own internal depth. </summary>
        public static bool WouldExceedDepth(IObjectScope hostScope, PrefabObject placement, Prefab template)
            => ObjectDepthUtils.WouldExceedDepth(hostScope, placement, template);
    }
}