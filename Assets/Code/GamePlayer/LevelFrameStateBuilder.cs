using System;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Utils;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Groups;
using Unity.Collections;
using Unity.Jobs;

namespace BH.GamePlayer
{
    public class LevelFrameStateBuilder : IDisposable
    {
        private readonly LevelPlayerSettings _playerSettings;

        public LevelFrameStateBuilder(LevelPlayerSettings playerSettings)
        {
            _playerSettings = playerSettings;
        }
        public void Dispose()
        {
            
        }

        // TODO found a way to parallelize jobs
        
        public void Build(ref LevelFrameState frameState, ref LevelState state, FrameData data)
        {
            {
                var handles = new NativeArray<JobHandle>(4, Allocator.TempJob);
                handles[0] = BuildIds(ref frameState, ref state, data);
                handles[1] = BuildTheme(ref frameState.FrameTheme, ref state.Themes, data);
                handles[2] = BuildCamera(ref frameState.FrameInstances, ref state.Camera, ref state.Settings, data);
                handles[3] = BuildPlayer(ref frameState.FramePlayerData, ref state.Player, data);
            
                var handle = JobHandle.CombineDependencies(handles);
                handles.Dispose();
                handle.Complete();
            }

            var hasIds = frameState.FrameIds.HasIds;
            var hasAudioIds = frameState.FrameIds.HasAudioIds;
            if (hasIds && hasAudioIds)
            {
                {
                    var handles = new NativeArray<JobHandle>(2, Allocator.TempJob);
                    handles[0] = BuildAudio(ref frameState, ref state, data);
                    handles[1] = BuildInstances(ref frameState, ref state, data);
            
                    var handle = JobHandle.CombineDependencies(handles);
                    handles.Dispose();
                    handle.Complete();
                }
                
                var instancesParentingJob = BuildInstancesParenting(ref frameState);
                instancesParentingJob.Complete();
            }
            else if (hasIds)
            {
                var instancesJob = BuildInstances(ref frameState, ref state, data);
                instancesJob.Complete();
                var instancesParentingJob = BuildInstancesParenting(ref frameState);
                instancesParentingJob.Complete();
            }
            else if (hasAudioIds)
            {
                var audioJob = BuildAudio(ref frameState, ref state, data);
                audioJob.Complete();
            }
        }

        // Step 1
        
        private JobHandle BuildIds(ref LevelFrameState frameState, ref LevelState state, FrameData data)
        {
            var job = new BuildIdsJob
            {
                Data = data,
                Ids = state.Ids,
                Instances = state.Instances,
                FrameIds = frameState.FrameIds,
            };
            var handle = job.Schedule();
            return handle;
        }
        private JobHandle BuildTheme(ref NativeReference<ThemeMatrix> frameTheme, ref ThemesGroup themes, FrameData data)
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
            ref SettingsGroup settings, FrameData data)
        {
            var job = new BuildCameraJob
            {
                Data = data,
                Camera = camera,
                Settings = settings,
                CameraHeight = _playerSettings.CameraHeight,
                FrameInstances = frameInstances,
                RealAspect = ComponentsMath.GetRealAspect(),
            };
            var handle = job.Schedule();
            return handle;
        }
        private JobHandle BuildPlayer(ref NativeReference<PlayerFrameData> framePlayerData, ref PlayerGroup player, FrameData data)
        {
            var job = new BuildPlayerJob
            {
                Data = data,
                Player = player,
                FramePlayerData = framePlayerData,
            };
            var handle = job.Schedule();
            return handle;
        }
        
        // Step 2
        
        private JobHandle BuildAudio(ref LevelFrameState frameState, ref LevelState state, FrameData data)
        {
            var job = new BuildAudioJob
            {
                Data = data,
                AudioIds = frameState.FrameIds.AudioIds,
                Audio = state.Audio,
                Noise = state.Settings.Noise,
                FrameAudio = frameState.FrameAudio,
            };
            var handle = job.Schedule(frameState.FrameIds.AudioTrackCount, 32);
            return handle;
        }
        private JobHandle BuildInstances(ref LevelFrameState frameState, ref LevelState state, FrameData data)
        {
            var job = new BuildInstancesJob
            {
                FrameData = data,
                LayerCoefficient = _playerSettings.LayerCoefficient,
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
            return handle;
        }
        
        // Step 3
        
        private JobHandle BuildInstancesParenting(ref LevelFrameState frameState)
        {
            var job = new BuildInstancesParentingJob
            {
                FrameIds = frameState.FrameIds,
                FrameInstances = frameState.FrameInstances,
                FrameTextureInstances = frameState.FrameTextureInstances,
                MaxChildInherit = _playerSettings.MaxChildInherit,
            };
            var handle = job.Schedule(frameState.FrameIds.InstanceCount, 32);
            return handle;
        }
    }
}