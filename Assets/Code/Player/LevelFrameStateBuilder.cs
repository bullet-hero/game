using System;
using BH.Player.Jobs;
using BH.Player.Models.Groups;
using Core;
using Core.Models;
using Core.Models.Groups;
using Unity.Collections;
using Unity.Jobs;

namespace BH.Player
{
    public class LevelFrameStateBuilder : IDisposable
    {
        private readonly LevelFrameStateSettings _frameStateSettings;

        public LevelFrameStateBuilder(LevelFrameStateSettings frameStateSettings)
        {
            _frameStateSettings = frameStateSettings;
        }
        public void Dispose()
        {
            
        }

        // TODO found a way to parallelize jobs (after fix frame issue)
        
        public void Build(ref LevelFrameState frameState, ref LevelState state, LevelPlayer.FrameData data)
        {
            BuildIds(ref frameState.FrameIds, ref state, data);
            
            BuildTheme(ref frameState.FrameTheme, ref state.Themes, data);
            BuildCamera(ref frameState.FrameCamera, ref state.Camera, ref state.Settings, data);
            
            BuildAudio(ref frameState, ref state, data);
            BuildInstances(ref frameState, ref state, data);
            
            BuildInstancesParenting(ref frameState);
        }

        private void BuildIds(ref IdsFrameGroup frameIds, ref LevelState state, LevelPlayer.FrameData data)
        {
            var job = new BuildIdsJob
            {
                Data = data,
                FrameIds = frameIds,
                
                Ids = state.Ids,
                Instances = state.Instances,
                InframeInstances = state.InframeInstances,
            };
            
            // necessary sync point, can't parallel this between jobs
            var handle = job.Schedule();
            handle.Complete();
        }
        private void BuildTheme(ref NativeReference<ThemeMatrix> frameTheme, ref ThemesGroup themes, LevelPlayer.FrameData data)
        {
            var job = new BuildThemeJob
            {
                Data = data,
                Themes = themes,
                OutputFrameTheme = frameTheme,
            };
            
            var handle = job.Schedule();
            handle.Complete();
        }
        private void BuildCamera(ref NativeReference<CameraContext> cameraContext, ref CameraGroup camera, 
            ref SettingsGroup settings, LevelPlayer.FrameData data)
        {
            var job = new BuildCameraJob
            {
                Data = data,
                Camera = camera,
                Settings = settings,
                CameraHeight = _frameStateSettings.CameraHeight,
                OutputCameraContext = cameraContext,
            };
            
            var handle = job.Schedule();
            handle.Complete();
        }
        private void BuildAudio(ref LevelFrameState frameState, ref LevelState state, LevelPlayer.FrameData data)
        {
            var job = new BuildAudioJob
            {
                Data = data,
                FrameIds = frameState.FrameIds,
                Audio = state.Audio,
                Noise = state.Settings.Noise,
                FrameAudio = frameState.FrameAudio,
            };

            var handle = job.Schedule(frameState.FrameIds.AudioTrackCount, 32);
            handle.Complete();
        }

        private void BuildInstances(ref LevelFrameState frameState, ref LevelState state, LevelPlayer.FrameData data)
        {
            // build only if it has anything to build, no ids - no build
            if (!frameState.FrameIds.HasIds) return;
            
            var job = new BuildInstancesJob
            {
                Data = data,
                LayerCoefficient = _frameStateSettings.LayerCoefficient,
                
                State = frameState,
                
                Noise = state.Settings.Noise,
                Id2ParentId = state.Ids.Id2ParentId,
                InstancesGroup = state.Instances,
                TextureInstances = state.TextureInstances,
                EffectInstances = state.EffectInstances,
                TextInstances = state.TextInstances,
            };
            
            var handle = job.Schedule(frameState.FrameIds.InstanceCount, 32);
            handle.Complete();
        }

        private void BuildInstancesParenting(ref LevelFrameState frameState)
        {
            // build only if has anything to build, no ids - no build
            if (!frameState.FrameIds.HasIds) return;
            
            var job = new BuildInstancesParentingJob
            {
                FrameInstances = frameState.FrameInstances,
            };
            
            var handle = job.Schedule(frameState.FrameIds.InstanceCount, 32);
            handle.Complete();
        }
    }
}