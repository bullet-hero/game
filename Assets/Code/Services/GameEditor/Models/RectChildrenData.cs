using System;
using BH.Core;
using BH.Core.Models.Instances;
using BH.Core.Services;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Models
{
    public readonly struct RectChildrenData
    {
        private readonly int _upObjectId;
        private readonly int _rightObjectId;
        private readonly int _downObjectId;
        private readonly int _leftObjectId;

        public RectChildrenData(LevelStateInframePool inframePool)
        {
            _upObjectId = inframePool.Get();
            _rightObjectId = inframePool.Get();
            _downObjectId = inframePool.Get();
            _leftObjectId = inframePool.Get();
        }
        public void Dispose(LevelStateInframePool inframePool)
        {
            inframePool.Return(_upObjectId);
            inframePool.Return(_rightObjectId);
            inframePool.Return(_downObjectId);
            inframePool.Return(_leftObjectId);
        }

        public void Create(float thickness, float4 color, int parentId, LevelStateBuilder builder, ref LevelState levelState)
        {
            var wSizeThickness = new float2(thickness * 2f, thickness);
            var hSizeThickness = new float2(thickness, thickness * 2f);
            
            var transformUp = new RectTransform2D(defaults.position,
                ValueRules.MaxLayer, defaults.rotation, wSizeThickness, defaults.scale,
                new float2(0f, 1f), new float2(1f, 1f), new float2(0.5f, 0f));
            var transformRight = new RectTransform2D(defaults.position,
                ValueRules.MaxLayer, defaults.rotation, hSizeThickness, defaults.scale,
                new float2(1f, 0f), new float2(1f, 1f), new float2(0f, 0.5f));
            var transformDown = new RectTransform2D(defaults.position,
                ValueRules.MaxLayer, defaults.rotation, wSizeThickness, defaults.scale,
                new float2(0f, 0f), new float2(1f, 0f), new float2(0.5f, 1f));
            var transformLeft = new RectTransform2D(defaults.position,
                ValueRules.MaxLayer, defaults.rotation, hSizeThickness, defaults.scale, 
                new float2(0f, 0f), new float2(0f, 1f), new float2(1f, 0.5f));
            
            builder.AddInframeTexture(_upObjectId, parentId,
                true, TextureInstance.Square, transformUp, color, ref levelState);
            builder.AddInframeTexture(_rightObjectId, parentId,
                true, TextureInstance.Square, transformRight, color, ref levelState);
            builder.AddInframeTexture(_downObjectId, parentId,
                true, TextureInstance.Square, transformDown, color, ref levelState);
            builder.AddInframeTexture(_leftObjectId, parentId,
                true, TextureInstance.Square, transformLeft, color, ref levelState);
        }
        public void Destroy(LevelStateBuilder builder, ref LevelState levelState)
        {
            builder.RemoveInframeTexture(_upObjectId, ref levelState);
            builder.RemoveInframeTexture(_rightObjectId, ref levelState);
            builder.RemoveInframeTexture(_downObjectId, ref levelState);
            builder.RemoveInframeTexture(_leftObjectId, ref levelState);
        }
    }
}