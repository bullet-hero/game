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
        
        [ReadOnly] public readonly int Frame;
        [ReadOnly] public readonly float Time;
        public FastNoise Noise;
        public CameraContext CameraContext;
        
        public NativeArray<float2> Pos;
        public NativeArray<float> Rot;
        public NativeArray<float2> Sca;

        public TransformInstancesJob(LevelPlayerData data, LevelInstance level, int frame, float time)
        {
            Ids = data.FrameIds;
            PosInstances = level.Pos;
            RotInstances = level.Rot;
            ScaInstances = level.Sca;

            Frame = frame;
            Time = time;
            Noise = data.Noise;
            CameraContext = level.CameraContext;

            Pos = data.Pos;
            Rot = data.Rot;
            Sca = data.Sca;
        }

        public void Execute(int index)
        {
            var id = Ids[index];
            
            Pos[id] = TransformInstanceMath.GetPos(id, Frame, Time, ref PosInstances, ref Noise, ref CameraContext);
            Rot[id] = TransformInstanceMath.GetRot(id, Frame, Time, ref RotInstances, ref Noise, ref CameraContext);
            Sca[id] = TransformInstanceMath.GetSca(id, Frame, Time, ref ScaInstances, ref Noise, ref CameraContext);
        }
    }
}