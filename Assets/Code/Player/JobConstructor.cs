using BH.Player.Jobs;
using BH.Shared;
using Core.Models;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Player
{
    public class JobConstructor
    {
        public TransformInstancesJob CreateTransformInstancesJob(LevelInstance levelInstance, int frame, float time, FastNoise noise, 
            NativeArray<int> ids, NativeArray<float3> posResult, NativeArray<quaternion> rotResult, NativeArray<float3> scaResult)
        {
            var job = new TransformInstancesJob
            {
                Ids = ids,
                PosInstances = levelInstance.Pos,
                RotInstances = levelInstance.Rot,
                ScaInstances = levelInstance.Sca,
                
                Framerate = levelInstance.Framerate,
                Frame = frame,
                Time = time,
                Noise = noise,
                CameraContext = levelInstance.CameraContext,
                
                Pos = posResult,
                Rot = rotResult,
                Sca = scaResult
            };
            return job;
        }
    }
}