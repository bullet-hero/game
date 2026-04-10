using System;
using BH.Player.Jobs;
using BH.Player.Math;
using BH.Player.Models;
using BH.Player.Models.Data;
using Core;
using Core.Math;
using Core.Models;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.Player
{
    /// <summary>
    /// Storage for player instance data
    /// </summary>
    public class LevelFrameData : IDisposable
    {
        public readonly int MaxInstances;
     
        public FrameIdData IdData;
        public FrameInstanceData InstanceData;
        public FrameTextureInstanceData TextureInstanceData;
        
        public CameraContext CameraContext;
        public ThemeMatrix ThemeMatrix;
        
        public LevelFrameData(LevelPlayerSettings settings)
        {
            MaxInstances = settings.MaxFrameInstances;
            
            IdData = new FrameIdData(MaxInstances);
            InstanceData = new FrameInstanceData(MaxInstances);
            TextureInstanceData = new FrameTextureInstanceData(MaxInstances, settings.TexturePresets.Count);
            
            CameraContext = CameraContext.Default;
            ThemeMatrix = ThemeMatrix.Default;
        }
        public void Dispose()
        {
            IdData.Dispose();
            InstanceData.Dispose();
            TextureInstanceData.Dispose();
        }
        
        public void BuildIndexes(LevelInstance levelInstance, int frame)
        {
            // necessary sync point, can't parallel this into job
            IdData.BuildIds(levelInstance, frame);
            IdData.BuildId2FrameIndex();
        }

        public void BuildTheme(LevelInstance levelInstance, int frame, float time)
        {
            ThemeMatrix = FrameMath.GetTheme(frame, time, ref levelInstance.ThemeData);
        }

        public void BuildCamera(LevelInstance levelInstance, LevelPlayerData playerData, 
            LevelPlayerSettings settings, int frame, float time)
        {
            var pos = FrameMath.GetPos(frame, time, ref levelInstance.CameraData.Pos, ref playerData.Noise);
            var rot = FrameMath.GetRot(frame, time, ref levelInstance.CameraData.Rot, ref playerData.Noise);
            var shake = FrameMath.GetShake(frame, time, ref levelInstance.CameraData.Shake, ref playerData.Noise);
            
            var aspect = levelInstance.CameraData.ScreenLimit.GetGameAspect();
            var zoom = FrameMath.GetZoom(frame, time, ref levelInstance.CameraData.Zoom, ref playerData.Noise);
            var screenSize = math.float2(settings.CameraHeight * aspect, settings.CameraHeight) * zoom;
            
            CameraContext = new CameraContext(pos + shake, screenSize, rot);
        }

        public void BuildInstancesJob(LevelInstance levelInstance, LevelPlayerData playerData, 
            LevelPlayerSettings settings, int frame, float time)
        {
            if (!IdData.HasIds) return;
            
            var job = new FrameInstanceJob
            {
                IdData = IdData,
                InstanceData = InstanceData,
                TextureInstanceData = TextureInstanceData,
                
                Id2ParentId = levelInstance.Id2ParentId,
                Frame = frame,
                Time = time,
                LayerCoefficient = settings.LayerCoefficient,
            
                Noise = playerData.Noise,
                CameraContext = CameraContext,
                ThemeMatrix = ThemeMatrix,
            
                Objects = levelInstance.Objects,
                TextureObjects = levelInstance.TextureObjects,
                TextureIndex2MaterialId = playerData.TextureIndex2MaterialId,
            };
            job.Schedule(IdData.FrameCount, 32).Complete();
        }
    }
}