using BH.Core;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services;
using BH.Core.Services.Pools;
using BH.SDK;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Models
{
    /// <summary> Single straight line overlay between two points, given in the parent's own absolute local units (same units as its Size). </summary>
    public readonly struct LineChildrenData
    {
        public readonly ObjectId ObjectId;

        public LineChildrenData(InframeObjectIdPool inframeObjectIdPool)
        {
            ObjectId = inframeObjectIdPool.Get();
        }
        public void Dispose(InframeObjectIdPool inframeObjectIdPool)
        {
            inframeObjectIdPool.Return(ObjectId);
        }

        public void UpdateColor(float4 color, ref LevelState levelState)
        {
            levelState.ShapeInstances.ColorStates[ObjectId, 0] = Color4X4KeyState.GetDefault(color);
        }
        public void UpdateTransform(float2 pointA, float2 pointB, float thickness, ref LevelState levelState)
        {
            levelState.Instances.SetInframe(ObjectId, BuildTransform(pointA, pointB, thickness, ValueRules.MaxLayer));
        }

        public void Create(float2 pointA, float2 pointB, float thickness, float4 color, ObjectId parentId,
            LevelStateBuilder builder, ref LevelState levelState)
        {
            builder.AddInframeShape(ObjectId, parentId, true,
                ShapeId.Square.Fill, ShapeId.Null,
                BuildTransform(pointA, pointB, thickness, ValueRules.MaxLayer), color, ref levelState);
        }
        public void Destroy(LevelStateBuilder builder, ref LevelState levelState)
        {
            builder.RemoveInframeShape(ObjectId, ref levelState);
        }

        // Callers draw axis-aligned segments only. RectTransform2D.Apply scales a child along its OWN
        // pre-rotation axes, so a rotated strip shears under a non-uniform parent Scale: rotation stays
        // 0 and length/thickness swap axes. The diagonal fallback below is exact for uniform scale only.
        public static RectTransform2D BuildTransform(float2 pointA, float2 pointB, float thickness, float layer)
        {
            var (position, rotation, size) = BuildSpan(pointA, pointB, thickness);
            return new RectTransform2D(position, layer, rotation, size,
                defaults.scale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        }

        /// <summary>
        /// The three fields of <see cref="BuildTransform"/> a moving line changes; the rest are written once
        /// at creation. Lets MarchingDashesJob rebuild a dash without composing a whole RectTransform2D.
        /// </summary>
        public static (float2 position, float rotation, float2 size) BuildSpan(float2 pointA, float2 pointB, float thickness)
        {
            var delta = pointB - pointA;
            var center = (pointA + pointB) * 0.5f;

            if (math.abs(delta.y) < 1e-5f)
                return (center, 0f, new float2(math.abs(delta.x), thickness));
            if (math.abs(delta.x) < 1e-5f)
                return (center, 0f, new float2(thickness, math.abs(delta.y)));

            return (center, math.atan2(delta.y, delta.x), new float2(math.length(delta), thickness));
        }
    }
}
