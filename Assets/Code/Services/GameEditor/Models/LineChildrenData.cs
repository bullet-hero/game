using BH.Core;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Models
{
    /// <summary> Single straight line overlay between two points, given in the parent's own absolute local units (same units as its Size). </summary>
    public readonly struct LineChildrenData
    {
        public readonly ObjectId ObjectId;

        public LineChildrenData(LevelStateInframePool inframePool)
        {
            ObjectId = inframePool.Get();
        }
        public void Dispose(LevelStateInframePool inframePool)
        {
            inframePool.Return(ObjectId);
        }

        public void UpdateColor(float4 color, ref LevelState levelState)
        {
            levelState.TextureInstances.ColorStates[ObjectId, 0] = Color4X4KeyState.GetDefault(color);
        }
        public void UpdateTransform(float2 pointA, float2 pointB, float thickness, ref LevelState levelState)
        {
            levelState.Instances.SetInframe(ObjectId, BuildTransform(pointA, pointB, thickness, ValueRules.MaxLayer));
        }

        public void Create(float2 pointA, float2 pointB, float thickness, float4 color, ObjectId parentId,
            LevelStateBuilder builder, ref LevelState levelState)
        {
            builder.AddInframeTexture(ObjectId, parentId, true,
                TextureResourceId.Square, BuildTransform(pointA, pointB, thickness, ValueRules.MaxLayer), color, ref levelState);
        }
        public void Destroy(LevelStateBuilder builder, ref LevelState levelState)
        {
            builder.RemoveInframeTexture(ObjectId, ref levelState);
        }

        public static RectTransform2D BuildTransform(float2 pointA, float2 pointB, float thickness, float layer)
        {
            var delta = pointB - pointA;
            var length = math.length(delta);
            var angle = math.atan2(delta.y, delta.x);
            var center = (pointA + pointB) * 0.5f;

            return new RectTransform2D(center, layer, angle, new float2(length, thickness),
                defaults.scale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        }
    }
}
