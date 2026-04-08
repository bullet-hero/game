using BH.Player.Components;
using BH.Player.Math;
using BH.Shared;
using BH.Shared.Collections;
using Core;
using Core.Models;
using Core.Models.Components;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.Player.Jobs
{
    [BurstCompile]
    public struct TransformInstancesJob : IJobParallelFor
    {
        [ReadOnly] public FlattenedList<PosInstance> PosInstances;
        [ReadOnly] public FlattenedList<RotInstance> RotInstances;
        [ReadOnly] public FlattenedList<ScaInstance> ScaInstances;
        
        [ReadOnly] public readonly int Frame;
        [ReadOnly] public readonly float Time;
        public FastNoise Noise;
        public CameraContext CameraContext;
        
        public NativeArray<InstanceTransform> Transforms;
        
        public TransformInstancesJob(LevelPlayerData data, LevelInstance level, int frame, float time)
        {
            PosInstances = level.Pos;
            RotInstances = level.Rot;
            ScaInstances = level.Sca;

            Frame = frame;
            Time = time;
            Noise = data.Noise;
            CameraContext = level.CameraContext;

            Transforms = data.Transforms;
        }

        public void Execute(int index)
        {
            var transform = new InstanceTransform
            {
                Pos = TransformInstanceMath.GetPos(index, Frame, Time, ref PosInstances, ref Noise, ref CameraContext),
                Rot = TransformInstanceMath.GetRot(index, Frame, Time, ref RotInstances, ref Noise, ref CameraContext),
                Sca = TransformInstanceMath.GetSca(index, Frame, Time, ref ScaInstances, ref Noise, ref CameraContext),
                LayerZ = 0f, // TODO layer
            };
            
            Transforms[index] = transform;
        }
    }
}