using System;
using BH.Player.Jobs;
using BH.Player.Models;
using BH.Player.Models.Groups;
using BH.Player.Utils;
using Core;
using Core.Math;
using Core.Models;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.Player
{
    /// <summary>
    /// Storage for player instance data
    /// </summary>
    public struct LevelFrameData : IDisposable
    {
        public readonly int MaxInstances;
     
        public FrameIdsGroup IdsGroup;
        public FrameInstancesGroup InstancesGroup;
        public FrameTextureInstancesGroup TextureInstancesGroup;
        
        public CameraContext CameraContext;
        public ThemeMatrix ThemeMatrix;
        
        public LevelFrameData(LevelPlayerSettings settings)
        {
            MaxInstances = settings.MaxFrameInstances;
            
            IdsGroup = new FrameIdsGroup(MaxInstances);
            InstancesGroup = new FrameInstancesGroup(MaxInstances);
            TextureInstancesGroup = new FrameTextureInstancesGroup(MaxInstances, settings.TexturePresets.Count);
            
            CameraContext = CameraContext.Default;
            ThemeMatrix = ThemeMatrix.Default;
        }
        public void Dispose()
        {
            IdsGroup.Dispose();
            InstancesGroup.Dispose();
            TextureInstancesGroup.Dispose();
        }

        public void BuildTheme(LevelState levelState, int frame, float time)
        {
            ThemeMatrix = FrameMath.GetTheme(frame, time, ref levelState.ThemesGroup);
        }

        public void BuildCamera(LevelState levelState, ref LevelPlayerData playerData, 
            LevelPlayerSettings settings, int frame, float time)
        {
            var pos = FrameMath.GetPos(frame, time, ref levelState.CameraGroup.Pos, ref playerData.Noise);
            var rot = FrameMath.GetRot(frame, time, ref levelState.CameraGroup.Rot, ref playerData.Noise);
            var shake = FrameMath.GetShake(frame, time, ref levelState.CameraGroup.Shake, ref playerData.Noise);
            
            var aspect = levelState.CameraGroup.ScreenLimit.GetGameAspect();
            var zoom = FrameMath.GetZoom(frame, time, ref levelState.CameraGroup.Zoom, ref playerData.Noise);
            var screenSize = math.float2(settings.CameraHeight * aspect, settings.CameraHeight) * zoom;
            
            CameraContext = new CameraContext(pos + shake, screenSize, rot);
        }

        public void BuildInstancesJob(LevelState levelState, ref LevelPlayerData playerData, 
            LevelPlayerSettings settings, int frame, float time)
        {
            if (!IdsGroup.HasIds) return;
            
            var job = new BuildInstancesJob
            {
                Frame = frame,
                Time = time,
                LayerCoefficient = settings.LayerCoefficient,
                
                IdsGroup = IdsGroup,
                InstancesGroup = InstancesGroup,
                TextureInstancesGroup = TextureInstancesGroup,
                
                CameraContext = CameraContext,
                ThemeMatrix = ThemeMatrix,
            
                TextureIndex2MaterialId = playerData.TextureIndex2MaterialId,
                Noise = playerData.Noise,
            
                Id2ParentId = levelState.IdsGroup.Id2ParentId,
                ObjectsGroup = levelState.ObjectsGroup,
                TextureObjectsGroup = levelState.TextureObjectsGroup,
            };
            job.Schedule(IdsGroup.FrameCount, 32).Complete();
        }
    }
}