using System;
using BH.Core;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Models
{
    public readonly struct RectChildrenData
    {
        public readonly int upObjectId;
        public readonly int rightObjectId;
        public readonly int downObjectId;
        public readonly int leftObjectId;

        public RectChildrenData(LevelStateInframePool inframePool)
        {
            upObjectId = inframePool.Get();
            rightObjectId = inframePool.Get();
            downObjectId = inframePool.Get();
            leftObjectId = inframePool.Get();
        }
        public void Dispose(LevelStateInframePool inframePool)
        {
            inframePool.Return(upObjectId);
            inframePool.Return(rightObjectId);
            inframePool.Return(downObjectId);
            inframePool.Return(leftObjectId);
        }

        public void UpdateColors(float4 color, ref LevelState levelState)
        {
            levelState.TextureInstances.ColorStates[upObjectId, 0] = Color4X4KeyState.GetDefault(color);
            levelState.TextureInstances.ColorStates[rightObjectId, 0] = Color4X4KeyState.GetDefault(color);
            levelState.TextureInstances.ColorStates[downObjectId, 0] = Color4X4KeyState.GetDefault(color);
            levelState.TextureInstances.ColorStates[leftObjectId, 0] = Color4X4KeyState.GetDefault(color);
        }
        public void UpdateColors(float4x4 colorsUp, float4x4 colorsRight,
            float4x4 colorsDown, float4x4 colorsLeft, ref LevelState levelState)
        {
            levelState.TextureInstances.ColorStates[upObjectId, 0] = Color4X4KeyState.GetDefault(colorsUp);
            levelState.TextureInstances.ColorStates[rightObjectId, 0] = Color4X4KeyState.GetDefault(colorsRight);
            levelState.TextureInstances.ColorStates[downObjectId, 0] = Color4X4KeyState.GetDefault(colorsDown);
            levelState.TextureInstances.ColorStates[leftObjectId, 0] = Color4X4KeyState.GetDefault(colorsLeft);
        }
        public void UpdateTransforms(float thickness, ref LevelState levelState)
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
            
            levelState.RectInstances.SetInframe(upObjectId, transformUp);
            levelState.RectInstances.SetInframe(rightObjectId, transformRight);
            levelState.RectInstances.SetInframe(downObjectId, transformDown);
            levelState.RectInstances.SetInframe(leftObjectId, transformLeft);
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
            
            builder.AddInframeTexture(upObjectId, parentId, true,
                TextureInstance.Square, transformUp, color, ref levelState);
            builder.AddInframeTexture(rightObjectId, parentId, true,
                TextureInstance.Square, transformRight, color, ref levelState);
            builder.AddInframeTexture(downObjectId, parentId, true,
                TextureInstance.Square, transformDown, color, ref levelState);
            builder.AddInframeTexture(leftObjectId, parentId, true,
                TextureInstance.Square, transformLeft, color, ref levelState);
        }
        public void Create(float thickness, float4x4 colorsUp, float4x4 colorsRight, float4x4 colorsDown,
            float4x4 colorsLeft, int parentId, LevelStateBuilder builder, ref LevelState levelState)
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
            
            builder.AddInframeTexture(upObjectId, parentId, true,
                TextureInstance.Square, transformUp, colorsUp, ref levelState);
            builder.AddInframeTexture(rightObjectId, parentId, true,
                TextureInstance.Square, transformRight, colorsRight, ref levelState);
            builder.AddInframeTexture(downObjectId, parentId, true,
                TextureInstance.Square, transformDown, colorsDown, ref levelState);
            builder.AddInframeTexture(leftObjectId, parentId, true,
                TextureInstance.Square, transformLeft, colorsLeft, ref levelState);
        }
        public void Destroy(LevelStateBuilder builder, ref LevelState levelState)
        {
            builder.RemoveInframeTexture(upObjectId, ref levelState);
            builder.RemoveInframeTexture(rightObjectId, ref levelState);
            builder.RemoveInframeTexture(downObjectId, ref levelState);
            builder.RemoveInframeTexture(leftObjectId, ref levelState);
        }
    }
}