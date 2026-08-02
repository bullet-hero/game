using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Shared.Logging;

namespace BH.Core.Utils
{
    // Layer is local to an object's immediate parent everywhere (editor and runtime alike) - this
    // is the edit-time (RectObject/IObjectScope) equivalent of what RectTransform2D.Apply already
    // does for the runtime NativeArray<RectTransform2D> pipeline (layer += parent.layer).
    public static class LayerMath
    {
        // Looks up objectId itself first - lets callers holding only a ParentObjectId (which may be
        // Null/Camera/LocalPlayer/PrefabRoot/missing) skip pre-validating it themselves; an
        // unresolved id simply contributes 0.
        public static int GetGlobalLayer(ObjectId objectId, IObjectScope scope) =>
            scope.Objects.TryGetValue(objectId, out var obj) ? GetGlobalLayer(obj, scope) : 0;

        // Convenience overload for callers that already hold the RectObject (timeline rebuild
        // loops), and works for a not-yet-inserted candidate object.
        public static int GetGlobalLayer(RectObject obj, IObjectScope scope)
        {
            var layer = obj.Layer;
            var parentId = obj.ParentObjectId;
            // RuleParentObjectIdValid doesn't check for parent cycles yet (BulletHeroSDK/CLAUDE.md
            // TODO) - guard defensively instead of trusting the data is acyclic.
            var guard = scope.Objects.Count;

            while (scope.Objects.TryGetValue(parentId, out var parent))
            {
                layer += parent.Layer;
                parentId = parent.ParentObjectId;

                if (--guard < 0)
                {
                    BHLogger.LogWarning($"Cycle detected resolving effective Layer from {obj.ObjectId}", null, nameof(LayerMath));
                    break;
                }
            }

            return layer;
        }
    }
}
