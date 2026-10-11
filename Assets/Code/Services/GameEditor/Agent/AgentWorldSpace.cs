using BH.Core;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> The space a position key's value is given in. </summary>
    public enum AgentSpace
    {
        /// <summary> What the file stores: the anchored position under the parent. </summary>
        Local,

        /// <summary> Where the object's pivot should land in the world. </summary>
        World,
    }

    /// <summary> The frame-dependent half of a world-space position key: the parent's composed transform at
    /// one frame. <see cref="AgentFrameProbe"/> answers it; a test fakes it. </summary>
    public interface IAgentWorldSpace
    {
        /// <summary> The anchored position that puts the object's pivot at <paramref name="world"/> on
        /// <paramref name="globalFrame"/>, built from <paramref name="state"/> as it stands now. </summary>
        bool TryWorldToLocal(ref LevelState state, ObjectId id, int globalFrame, float2 world, out float2 local,
            out string error);
    }

    /// <summary> <c>key</c> on <c>position</c> with <c>space: "world"</c>: what may be converted, and the
    /// conversion. A root holds its world point already; a child goes through its parent. </summary>
    public static class AgentWorldSpace
    {
        /// <summary> Rewrites the literal position of <paramref name="key"/> from world to local in place.
        /// False with <paramref name="error"/> when it cannot be. </summary>
        public static bool TryApply(IAgentWorldSpace space, bool inTemplate, RectObject obj, int globalFrame,
            IKeyframe key, ref LevelState state, out string error)
        {
            if (!TryGetLiteral(key, out var literal, out var kind))
            {
                error = $"space \"world\" needs a literal position {{x, y}}; a {kind} value has no single " +
                        "world point.";
                return false;
            }

            if (inTemplate)
            {
                error = "space \"world\" is not available inside a template: the built frame holds the " +
                        "level's objects, not the template's.";
                return false;
            }

            error = null;
            if (!obj.ParentObjectId.IsNotNull()) return true;

            if (space == null)
            {
                error = "space \"world\" needs the editor's frame probe, which is not available here.";
                return false;
            }

            if (!space.TryWorldToLocal(ref state, obj.ObjectId, globalFrame, new float2(literal.X, literal.Y),
                    out var local, out error))
                return false;

            literal.X = local.x;
            literal.Y = local.y;
            return true;
        }

        /// <summary> The literal vector a position key holds. False for a random or other computed value,
        /// with its kind named. </summary>
        public static bool TryGetLiteral(IKeyframe key, out Vector2Value literal, out string kind)
        {
            literal = null;
            if (key is not PosKey position)
            {
                kind = key?.GetType().Name ?? "missing";
                return false;
            }

            kind = position.Pos?.GetType().Name ?? "missing";
            literal = position.Pos as Vector2Value;
            return literal != null;
        }

        /// <summary> The local position for a child whose own anchors and pivot are in
        /// <paramref name="childLocal"/>; false when the parent's scale is zero. </summary>
        public static bool TryConvert(in RectTransform2D parentGlobal, in RectTransform2D childLocal, float2 world,
            out float2 local)
            => RectTransform2DMath.WorldToLocal(parentGlobal, childLocal.anchorMin, childLocal.anchorMax,
                childLocal.pivot, world, out local);
    }
}
