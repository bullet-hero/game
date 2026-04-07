using BH.Shared;
using Core.Math;
using Core.Models;
using Core.Models.Components;
using Core.Models.Values;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Player.Math
{
    [BurstCompile]
    public static class TransformInstanceMath
    {
        public static float3 GetPos(int index, int frame, float time, float layerZ,
            ref FlattenedArray<PosInstance> instances, ref FastNoise noise, ref CameraContext cameraContext)
        {
            var length = instances.Lengths[index];
            if (length == 0) return new float3(0f, 0f, layerZ);
            
            var offset = instances.Offsets[index];
            var slice = new NativeSlice<PosInstance>(instances.Data.AsArray(), offset, length);
            FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetPos(ref noise, ref cameraContext, layerZ);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetPos(ref noise, ref cameraContext, layerZ);
            var endValue = endInstance.GetPos(ref noise, ref cameraContext, layerZ);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }
        
        public static float GetRot(int index, int frame, float time,
            ref FlattenedArray<RotInstance> instances, ref FastNoise noise, ref CameraContext cameraContext)
        {
            var length = instances.Lengths[index];
            if (length == 0) return 0f;
            
            var offset = instances.Offsets[index];
            var slice = new NativeSlice<RotInstance>(instances.Data.AsArray(), offset, length);
            FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetRot(ref noise, ref cameraContext);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetRot(ref noise, ref cameraContext);
            var endValue = endInstance.GetRot(ref noise, ref cameraContext);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }

        public static float2 GetSca(int index, int frame, float time,
            ref FlattenedArray<ScaInstance> instances, ref FastNoise noise, ref CameraContext cameraContext)
        {
            var length = instances.Lengths[index];
            if (length == 0) return new float2(1f, 1f);
            
            var offset = instances.Offsets[index];
            var slice = new NativeSlice<ScaInstance>(instances.Data.AsArray(), offset, length);
            FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetSca(ref noise, ref cameraContext);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetSca(ref noise, ref cameraContext);
            var endValue = endInstance.GetSca(ref noise, ref cameraContext);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }
        
        private static void FindMatchIndexes<TComponent>(ref NativeSlice<TComponent> slice, int frame,
            out int lowestIndex, out int highestIndex) where TComponent : unmanaged, IKeyframeInstance
        {
            if (slice.Length == 1)
            {
                lowestIndex = 0;
                highestIndex = 0;
                return;
            }

            lowestIndex = -1;
            highestIndex = -1;
            unsafe
            {
                var slicePtr = (TComponent*)slice.GetUnsafeReadOnlyPtr();
                for (var index = 0; index < slice.Length; index++)
                {
                    var indexFrame = slicePtr[index].GetFrame();
                    
                    if (indexFrame < frame) // update all the time
                        lowestIndex = index;
                    else if (indexFrame > frame && highestIndex == -1) // update only once
                        highestIndex = index;
                    else // absolute match
                    {
                        lowestIndex = index;
                        highestIndex = index;
                        return;
                    }
                }
            }
            
            // anything must match, if not - this case must catch upper
            Debug.Assert(lowestIndex != -1 || highestIndex != -1, "No matches for item");
            
            if (highestIndex == -1) // therefore lowestIndex != -1
            {
                // case if contains only low bound, therefore high = low
                highestIndex = lowestIndex;
                return;
            }
            if (lowestIndex == -1) // therefore highestIndex != -1
            {
                // case if contains only high bound, therefore low = high
                lowestIndex = highestIndex;
                return;
            }
            
            // Case for 2 points, do nothing in this case
            Debug.Assert(lowestIndex != -1 && highestIndex != -1, "Both bounds indexes must be initialized");
        }
    }
}