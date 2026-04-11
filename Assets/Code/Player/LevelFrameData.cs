using System;
using BH.Player.Jobs;
using BH.Player.Models;
using BH.Player.Models.Data;
using BH.Player.Utils;
using Core;
using Core.Math;
using Core.Models;
using Core.Models.Data;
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
     
        public FrameIdsData IdsData;
        public FrameInstanceData InstanceData;
        public FrameTextureInstanceData TextureInstanceData;
        
        public CameraContext CameraContext;
        public ThemeMatrix ThemeMatrix;
        
        public LevelFrameData(LevelPlayerSettings settings)
        {
            MaxInstances = settings.MaxFrameInstances;
            
            IdsData = new FrameIdsData(MaxInstances);
            InstanceData = new FrameInstanceData(MaxInstances);
            TextureInstanceData = new FrameTextureInstanceData(MaxInstances, settings.TexturePresets.Count);
            
            CameraContext = CameraContext.Default;
            ThemeMatrix = ThemeMatrix.Default;
        }
        public void Dispose()
        {
            IdsData.Dispose();
            InstanceData.Dispose();
            TextureInstanceData.Dispose();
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
            if (!IdsData.HasIds) return;
            
            var job = new FrameInstanceJob
            {
                Frame = frame,
                Time = time,
                LayerCoefficient = settings.LayerCoefficient,
                
                IdsData = IdsData,
                InstanceData = InstanceData,
                TextureInstanceData = TextureInstanceData,
                
                CameraContext = CameraContext,
                ThemeMatrix = ThemeMatrix,
            
                TextureIndex2MaterialId = playerData.TextureIndex2MaterialId,
                Noise = playerData.Noise,
            
                Id2ParentId = levelInstance.IdsData.Id2ParentId,
                ObjectsData = levelInstance.ObjectsData,
                TextureObjectsData = levelInstance.TextureObjectsData,
            };
            job.Schedule(IdsData.FrameCount, 32).Complete();
        }
    }
}