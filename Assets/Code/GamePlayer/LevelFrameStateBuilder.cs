using System;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Utils;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models.Groups;
using Unity.Collections;
using Unity.Jobs;

namespace BH.GamePlayer
{
    public class LevelFrameStateBuilder : IDisposable
    {
        private readonly LevelFrameStateSettings _stateSettings;

        public LevelFrameStateBuilder(LevelFrameStateSettings stateSettings)
        {
            _stateSettings = stateSettings;
        }
        public void Dispose()
        {
            
        }

        // TODO found a way to parallelize jobs (after fix frame issue)
        
        public void Build(ref LevelFrameState frameState, ref LevelState state, LevelPlayer.FrameData data)
        {
            BuildIds(ref frameState, ref state, data);
            
            var themeHandle = BuildTheme(ref frameState.FrameTheme, ref state.Themes, data);
            var cameraHandle = BuildCamera(ref frameState.FrameInstances, ref state.Camera, ref state.Settings, data);
            var audioHandle = BuildAudio(ref frameState, ref state, data);
            var handle = JobHandle.CombineDependencies(themeHandle, audioHandle, cameraHandle);
            handle.Complete();
            
            // build only if state has anything to build, no ids - no build
            if (frameState.FrameIds.HasIds)
            {
                BuildInstances(ref frameState, ref state, data);
                BuildInstancesParenting(ref frameState);
            }
        }

        private void BuildIds(ref LevelFrameState frameState, ref LevelState state, LevelPlayer.FrameData data)
        {
            var job = new BuildIdsJob
            {
                Data = data,
                Ids = state.Ids,
                Instances = state.Instances,
                FrameIds = frameState.FrameIds,
            };
            
            // necessary sync point, can't parallel this between jobs
            var handle = job.Schedule();
            handle.Complete();
        }
        private JobHandle BuildTheme(ref NativeReference<ThemeMatrix> frameTheme, ref ThemesGroup themes, LevelPlayer.FrameData data)
        {
            var job = new BuildThemeJob
            {
                Data = data,
                Themes = themes,
                OutputFrameTheme = frameTheme,
            };
            
            var handle = job.Schedule();
            return handle;
        }
        private JobHandle BuildCamera(ref InstancesFrameGroup frameInstances, ref CameraGroup camera, 
            ref SettingsGroup settings, LevelPlayer.FrameData data)
        {
            var job = new BuildCameraJob
            {
                Data = data,
                Camera = camera,
                Settings = settings,
                CameraHeight = _stateSettings.CameraHeight,
                FrameInstances = frameInstances,
                RealAspect = ComponentsMath.GetRealAspect(),
            };
            
            var handle = job.Schedule();
            return handle;
        }
        private JobHandle BuildAudio(ref LevelFrameState frameState, ref LevelState state, LevelPlayer.FrameData data)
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
            return handle;
        }

        private void BuildInstances(ref LevelFrameState frameState, ref LevelState state, LevelPlayer.FrameData data)
        {
            var job = new BuildInstancesJob
            {
                Data = data,
                LayerCoefficient = _stateSettings.LayerCoefficient,
                FrameTheme = frameState.FrameTheme,
                
                Noise = state.Settings.Noise,
                Id2ParentId = state.Ids.Id2ParentId,
                InstancesGroup = state.Instances,
                TextureInstances = state.TextureInstances,
                EffectInstances = state.EffectInstances,
                TextInstances = state.TextInstances,
                
                FrameInstances = frameState.FrameInstances,
                FrameTextureInstances = frameState.FrameTextureInstances,
                FrameEffectInstances = frameState.FrameEffectInstances,
                FrameTextInstances = frameState.FrameTextInstances,
                
                Ids = frameState.FrameIds.Ids,
                Id2InstanceIndex = frameState.FrameIds.Id2InstanceIndex,
                ParentFrameIndexes = frameState.FrameIds.ParentFrameIndexes,
                Index2TextureIndex = frameState.FrameIds.Index2TextureIndex,
                Index2EffectIndex = frameState.FrameIds.Index2EffectIndex,
                Index2TextIndex = frameState.FrameIds.Index2TextIndex,
            };
            
            var handle = job.Schedule(frameState.FrameIds.InstanceCount, 32);
            handle.Complete();
        }

        private void BuildInstancesParenting(ref LevelFrameState frameState)
        {
            var job = new BuildInstancesParentingJob
            {
                FrameIds = frameState.FrameIds,
                FrameInstances = frameState.FrameInstances,
                MaxChildInherit = _stateSettings.MaxChildInherit,
            };
            
            var handle = job.Schedule(frameState.FrameIds.InstanceCount, 32);
            handle.Complete();
        }
    }
}