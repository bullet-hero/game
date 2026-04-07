using BH.Player.Math;
using BH.Shared;
using Core.Models;
using Core.Models.Components;
using Core.Models.Values;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.Player.Jobs
{
    [BurstCompile]
    public struct TransformInstancesJob : IJobParallelFor
    {
        [ReadOnly] public NativeList<int> Ids;
        [ReadOnly] public FlattenedArray<PosInstance> PosInstances;
        [ReadOnly] public FlattenedArray<RotInstance> RotInstances;
        [ReadOnly] public FlattenedArray<ScaInstance> ScaInstances;
        
        [ReadOnly] public int Frame;
        [ReadOnly] public float Time;
        public FastNoise Noise;
        public CameraContext CameraContext;
        
        public NativeArray<float3> Pos;
        public NativeArray<float> Rot;
        public NativeArray<float2> Sca;
        
        public void Execute(int index)
        {
            var id = Ids[index];
            
            Pos[id] = InstanceMath.GetPos(id, Frame, Time, 0f, ref PosInstances, ref Noise, ref CameraContext);
            Rot[id] = InstanceMath.GetRot(id, Frame, Time, ref RotInstances, ref Noise, ref CameraContext);
            Sca[id] = InstanceMath.GetSca(id, Frame, Time, ref ScaInstances, ref Noise, ref CameraContext);
        }
    }
}