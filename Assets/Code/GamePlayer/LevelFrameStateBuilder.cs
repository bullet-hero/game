using System;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Utils;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Groups;
using BH.SDK;
using BH.Shared;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer
{
    public class LevelFrameStateBuilder : IDisposable
    {
        private readonly LevelPlayerSettings _playerSettings;

        /// <summary> Colliders Only: level shapes draw as their colliders, level effects are hidden. </summary>
        public bool CollidersOnly;

        /// <summary> Colliders Only with alpha: every level shape goes to the transparent pool. </summary>
        public bool CollidersOnlyTransparent;

        /// <summary> The flat fill colour, one per corner. </summary>
        public float4x4 CollidersOnlyColor;

        public LevelFrameStateBuilder(LevelPlayerSettings playerSettings)
        {
            _playerSettings = playerSettings;
        }

        public void Dispose()
        {
        }

        // The subset of Build that answers "where is everything solid" and nothing else. It exists for
        // the bot's lookahead, which builds a SECOND frame every few ticks and reads only three things
        // out of it - which ids are alive, where the camera is, and each object's composed transform,
        // collider and active mask.
        //
        // What it skips and what that costs: the theme (so FrameTheme is stale and every colour
        // BuildInstancesJob resolves is wrong - unread, since nothing here draws), the audio pass,
        // the background colour and the whole post-processing pass. Nothing skipped feeds a global
        // transform or a collider id, which is the entire contract.
        //
        // THE PLAYER TRACKS ARE OPTIONAL AND DEFAULT TO OFF, which is the reflex bot's case: it reads
        // the avatar's radius off the LIVE frame, since it plans for the tick it is in. A whole-level
        // bake cannot - the level's own Player tracks resize the avatar, slow it down, hide it and
        // take control away at frames the bake will never live through - and FramePlayerData is
        // constructed as PlayerFrameData.Default, so skipping the job does not read as missing data.
        // It reads as a level where the player is always visible, always steering and always size 1,
        // which is a plausible lie and therefore the worst kind.
        //
        // It is additive and removable: Build is untouched, and deleting this method costs the bot
        // some speed and nothing else. Anything that RENDERS a frame must call Build.

        /// <summary>
        /// Builds only the geometry of a frame - ids, camera, transforms, colliders, and optionally
        /// the player tracks. See the note above for what is deliberately left stale.
        /// </summary>
        public void BuildGeometry(ref LevelFrameState frameState, ref LevelState state, FrameData data,
            bool withPlayer = false)
        {
            {
                var count = withPlayer ? 3 : 2;
                var handles = new NativeArray<JobHandle>(count, Allocator.Temp);
                handles[0] = BuildIds(ref frameState, ref state, data, data);
                handles[1] = BuildCamera(ref frameState.FrameInstances, ref state.Camera,
                    ref state.Settings, data);
                if (withPlayer)
                    handles[2] = BuildPlayer(ref frameState.FramePlayerData, ref state.Player,
                        ref state.Settings, data);

                var handle = JobHandle.CombineDependencies(handles);
                handles.Dispose();
                handle.Complete();
            }

            if (!frameState.FrameIds.HasIds) return;

            BuildInstances(ref frameState, ref state, data).Complete();
            BuildInstancesParenting(ref state, ref frameState).Complete();
        }

        public void Build(ref LevelFrameState frameState, ref LevelState state, FrameData data) =>
            Build(ref frameState, ref state, data, data);

        /// <summary> Builds a frame whose audio tracks are resolved at <paramref name="audioData"/>
        /// instead of <paramref name="data"/> - see LevelPlayer.StartAudioClock. Everything else,
        /// the visuals included, follows <paramref name="data"/>. </summary>
        public void Build(ref LevelFrameState frameState, ref LevelState state, FrameData data, FrameData audioData)
        {
            // Step 1

            {
                var handles = new NativeArray<JobHandle>(4, Allocator.Temp);
                handles[0] = BuildIds(ref frameState, ref state, data, audioData);
                handles[1] = BuildTheme(ref frameState.FrameTheme, ref state.Themes, data);
                handles[2] = BuildCamera(ref frameState.FrameInstances, ref state.Camera, ref state.Settings, data);
                handles[3] = BuildPlayer(ref frameState.FramePlayerData, ref state.Player, ref state.Settings, data);

                var handle = JobHandle.CombineDependencies(handles);
                handles.Dispose();
                handle.Complete();
            }

            // Step 2

            var hasIds = frameState.FrameIds.HasIds;
            var hasAudioIds = frameState.FrameIds.HasAudioIds;
            if (hasIds && hasAudioIds)
            {
                {
                    var handles = new NativeArray<JobHandle>(4, Allocator.Temp);
                    handles[0] = BuildAudio(ref frameState, ref state, audioData);
                    handles[1] = BuildInstances(ref frameState, ref state, data);
                    handles[2] = BuildCameraColor(ref frameState, ref state, data);
                    handles[3] = BuildPostProcessing(ref frameState, ref state, data);

                    var handle = JobHandle.CombineDependencies(handles);
                    handles.Dispose();
                    handle.Complete();
                }
                {
                    var instancesParentingJob = BuildInstancesParenting(ref state, ref frameState);
                    instancesParentingJob.Complete();
                }
            }
            else if (hasIds)
            {
                {
                    var handles = new NativeArray<JobHandle>(3, Allocator.Temp);
                    handles[0] = BuildInstances(ref frameState, ref state, data);
                    handles[1] = BuildCameraColor(ref frameState, ref state, data);
                    handles[2] = BuildPostProcessing(ref frameState, ref state, data);

                    var handle = JobHandle.CombineDependencies(handles);
                    handles.Dispose();
                    handle.Complete();
                }
                {
                    var instancesParentingJob = BuildInstancesParenting(ref state, ref frameState);
                    instancesParentingJob.Complete();
                }
            }
            else if (hasAudioIds)
            {
                {
                    var handles = new NativeArray<JobHandle>(3, Allocator.Temp);
                    handles[0] = BuildAudio(ref frameState, ref state, audioData);
                    handles[1] = BuildCameraColor(ref frameState, ref state, data);
                    handles[2] = BuildPostProcessing(ref frameState, ref state, data);

                    var handle = JobHandle.CombineDependencies(handles);
                    handles.Dispose();
                    handle.Complete();
                }
            }
        }

        // Step 1

        private JobHandle BuildIds(ref LevelFrameState frameState, ref LevelState state, FrameData data,
            FrameData audioData)
        {
            var job = new BuildIdsJob
            {
                Data = data,
                AudioFrame = audioData.Frame,

                Frame2Id = state.Ids.Frame2Id,
                Audio2Id = state.Ids.Audio2Id,
                InframeIds = state.Ids.InframeIds,

                ObjectTypes = state.Instances.ObjectTypes,
                ShapeInstances = state.ShapeInstances,
                CollidersOnly = CollidersOnly,
                CollidersOnlyTransparent = CollidersOnlyTransparent,

                FrameIds = frameState.FrameIds,
            };
            var handle = job.Schedule();
            return handle;
        }

        private JobHandle BuildTheme(ref NativeReference<ThemeMatrix> frameTheme, ref ThemesGroup themes,
            FrameData data)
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

        private JobHandle BuildEffects(ref NativeReference<ThemeMatrix> frameTheme, ref ThemesGroup themes,
            FrameData data)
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
                FrameInstances = frameInstances,
                RealAspect = CameraMath.GetRealAspect(),
            };
            var handle = job.Schedule();
            return handle;
        }

        private JobHandle BuildCameraColor(ref LevelFrameState frameState, ref LevelState state, FrameData data)
        {
            var job = new BuildCameraColorJob
            {
                Data = data,
                Camera = state.Camera,
                Seed = state.Settings.Seed,
                FrameTheme = frameState.FrameTheme,
                FrameBackground = frameState.FrameBackground,
            };
            var handle = job.Schedule();
            return handle;
        }

        private JobHandle BuildPlayer(ref NativeReference<PlayerFrameData> framePlayerData,
            ref PlayerGroup player, ref SettingsGroup settings, FrameData data)
        {
            var job = new BuildPlayerJob
            {
                Data = data,
                Player = player,
                Settings = settings,
                FramePlayerData = framePlayerData,
            };
            var handle = job.Schedule();
            return handle;
        }

        private JobHandle BuildPostProcessing(ref LevelFrameState frameState, ref LevelState state, FrameData data)
        {
            var job = new BuildPostProcessingJob
            {
                Data = data,
                PostProcessing = state.PostProcessing,
                Seed = state.Settings.Seed,
                FrameTheme = frameState.FrameTheme,
                OutputFramePostProcessing = frameState.FramePostProcessing,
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
                Seed = state.Settings.Seed,
                FrameAudio = frameState.FrameAudio,
            };
            var handle = job.Schedule(frameState.FrameIds.AudioTrackCount, constants.jobInnerBatchCount);
            return handle;
        }

        private JobHandle BuildInstances(ref LevelFrameState frameState, ref LevelState state, FrameData data)
        {
            var job = new BuildInstancesJob
            {
                FrameData = data,
                FrameTheme = frameState.FrameTheme,

                Seed = state.Settings.Seed,
                Id2ParentId = state.Ids.Id2ParentId,
                RectInstancesGroup = state.Instances,
                ShapeInstances = state.ShapeInstances,
                EffectInstances = state.EffectInstances,
                TextInstances = state.TextInstances,

                CollidersOnly = CollidersOnly,
                CollidersOnlyTransparent = CollidersOnlyTransparent,
                CollidersOnlyColor = CollidersOnlyColor,

                FrameObjectTypes = frameState.FrameInstances.FrameObjectTypes,
                LocalActiveMasks = frameState.FrameInstances.LocalActiveMasks,
                LocalTransforms = frameState.FrameInstances.LocalTransforms,

                ColliderIds = frameState.FrameShapeInstances.ColliderIds,
                MaterialIds = frameState.FrameShapeInstances.MaterialIds,
                MeshIds = frameState.FrameShapeInstances.MeshIds,
                ShapeUVs = frameState.FrameShapeInstances.ShapeUVs,
                ShapeColorMatrices = frameState.FrameShapeInstances.ShapeColorMatrices,

                EffectData = frameState.FrameEffectInstances.EffectData,
                EffectUpdateMasks = frameState.FrameEffectInstances.EffectUpdateMasks,
                EffectProperties = frameState.FrameEffectInstances.EffectProperties,
                EffectRenders = frameState.FrameEffectInstances.EffectRenders,

                TextObjectIds = frameState.FrameTextInstances.TextObjectIds,
                FrameTextData = frameState.FrameTextInstances.FrameTextData,

                ParentFrameIndexes = frameState.FrameIds.ParentFrameIndexes,

                Ids = frameState.FrameIds.Ids,
                Id2Index = frameState.FrameIds.Id2Index,
                Index2ShapeIndex = frameState.FrameIds.Index2ShapeIndex,
                Index2EffectIndex = frameState.FrameIds.Index2EffectIndex,
                Index2TextIndex = frameState.FrameIds.Index2TextIndex,
            };
            var handle = job.Schedule(frameState.FrameIds.InstanceCount, constants.jobInnerBatchCount);
            return handle;
        }

        // Step 3

        private JobHandle BuildInstancesParenting(ref LevelState state, ref LevelFrameState frameState)
        {
            var job = new BuildInstancesParentingJob
            {
                MaxChildInherit = _playerSettings.MaxChildInherit,
                CollidersOnly = CollidersOnly,

                FrameIds = frameState.FrameIds,

                FrameObjectTypes = frameState.FrameInstances.FrameObjectTypes,
                LocalActiveMasks = frameState.FrameInstances.LocalActiveMasks,
                LocalTransforms = frameState.FrameInstances.LocalTransforms,

                GlobalActiveMasks = frameState.FrameInstances.GlobalActiveMasks,
                GlobalTransforms = frameState.FrameInstances.GlobalTransforms,

                ShapeVisibles = frameState.FrameShapeInstances.ShapeVisibles,
                ShapeMatrices = frameState.FrameShapeInstances.ShapeMatrices,
                MeshIds = frameState.FrameShapeInstances.MeshIds,

                EffectRenders = frameState.FrameEffectInstances.EffectRenders,
            };
            var handle = job.Schedule(frameState.FrameIds.InstanceCount, constants.jobInnerBatchCount);
            return handle;
        }
    }
}