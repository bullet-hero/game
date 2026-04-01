using BH.Shared;
using Core.Math;
using Core.Models;
using Core.Models.Components;
using Core.Models.Values;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Player.Jobs
{
    public struct TransformInstancesJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<int> Ids;
        [ReadOnly] public FlattenedArray<PosInstance> PosInstances;
        [ReadOnly] public FlattenedArray<RotInstance> RotInstances;
        [ReadOnly] public FlattenedArray<ScaInstance> ScaInstances;
        
        [ReadOnly] public int Frame;
        public FastNoise Noise;
        public CameraContext CameraContext;
        
        public NativeArray<float3> Pos;
        public NativeArray<quaternion> Rot;
        public NativeArray<float3> Sca;
        
        public void Execute(int index)
        {
            var id = Ids[index];
            Pos[index] = GetPos(id);
            // TODO Rot and Sca
        }

        public float3 GetPos(int index)
        {
            var slice = PosInstances.GetSlice(index);
            if (slice.Length == 1) return slice[0].GetPos(ref Noise, ref CameraContext, 0);
            
            int lowestIndex = -1, highestIndex = -1;
            for (var i = 0; i < slice.Length; i++)
            {
                var pos = slice[i];
                
                if (pos.Frame < Frame) // update all the time
                    lowestIndex = i;
                else if (pos.Frame > Frame && highestIndex == -1) // update only once
                    highestIndex = i;
                else return pos.GetPos(ref Noise, ref CameraContext, 0); // absolute match
            }
            
            Debug.Assert(lowestIndex == -1 && highestIndex == -1, "No matches for item");
            
            if (lowestIndex != -1 && highestIndex == -1)
                return slice[lowestIndex].GetPos(ref Noise, ref CameraContext, 0);
            if (lowestIndex == -1 && highestIndex != -1)
                return slice[highestIndex].GetPos(ref Noise, ref CameraContext, 0);

            var startPos = slice[lowestIndex];
            var endPos = slice[highestIndex];
            
            var startVec = startPos.GetPos(ref Noise, ref CameraContext, 0);
            var endVec = endPos.GetPos(ref Noise, ref CameraContext, 0);
            var t = (float)(Frame - startPos.Frame) / (endPos.Frame - startPos.Frame);
            return math.lerp(startVec, endVec, Easings.Get(t, endPos.Ease)); // take last
        }
    }
}