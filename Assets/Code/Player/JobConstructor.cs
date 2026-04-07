using BH.Player.Jobs;
using Core.Models;

namespace BH.Player
{
    public class JobConstructor
    {
        public TransformInstancesJob CreateTransformInstancesJob(LevelInstance levelInstance, 
            int frame, float time, LevelPlayerData data)
        {
            var job = new TransformInstancesJob
            {
                Ids = data.Ids,
                PosInstances = levelInstance.Pos,
                RotInstances = levelInstance.Rot,
                ScaInstances = levelInstance.Sca,
                
                Frame = frame,
                Time = time,
                Noise = data.Noise,
                CameraContext = levelInstance.CameraContext,
                
                Pos = data.Pos,
                Rot = data.Rot,
                Sca = data.Sca,
            };
            return job;
        }
    }
}