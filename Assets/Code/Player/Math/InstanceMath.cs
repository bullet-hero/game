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
    public static class InstanceMath
    {
        public static float3 GetPos(int index, int frame, float time, float layerZ,
            ref FlattenedArray<PosInstance> posInstances, ref FastNoise noise, ref CameraContext cameraContext)
        {
            var slice = posInstances.GetSlice(index);
            FindMatchIndexes(slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var pos = slice[lowestIndex];
                return pos.GetPos(ref noise, ref cameraContext, 0);
            }
            
            // 2 elements case
            var startPos = slice[lowestIndex];
            var endPos = slice[highestIndex];
            
            var startVec = startPos.GetPos(ref noise, ref cameraContext, 0);
            var endVec = endPos.GetPos(ref noise, ref cameraContext, 0);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startPos.Time) / (endPos.Time - startPos.Time);
            t = Easings.Get(t, endPos.Ease); // take ease from end
            
            return math.lerp(startVec, endVec, t);
        }

        private static void FindMatchIndexes<TComponent>(NativeSlice<TComponent> slice, int frame,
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
                var ptr = (TComponent*)slice.GetUnsafeReadOnlyPtr();
                for (var i = 0; i < slice.Length; i++)
                {
                    var componentFrame = ptr[i].GetFrame();
                    
                    if (componentFrame < frame) // update all the time
                        lowestIndex = i;
                    else if (componentFrame > frame && highestIndex == -1) // update only once
                        highestIndex = i;
                    else // absolute match
                    {
                        lowestIndex = i;
                        highestIndex = i;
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
            
            Debug.Assert(lowestIndex != -1 && highestIndex != -1, "Both bounds indexes must be initialized");
        }
    }
}