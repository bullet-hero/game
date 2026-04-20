using System;
using System.Collections.Generic;
using System.Linq;
using BH.Shared;
using BH.Shared.Collections;
using BHSDK.Models;
using BHSDK.Models.Audio;
using BHSDK.Models.Enum;
using BHSDK.Models.Objects;
using Core.Models;
using Core.Models.Groups;
using Core.Models.Keyframes;
using Core.Models.Objects;
using Core.Models.Values;
using Core.Services;
using Core.Utils;
using Cysharp.Threading.Tasks;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using vertoker.UnityIntervalTree.Native;
using Object = BHSDK.Models.Base.Object;

namespace Core
{
    public class LevelStateBuilder : IDisposable
    {
        private readonly LevelStateSettings _settings;
        private readonly TextureRegistry _textureRegistry;
        private readonly ResourceManager _resourceManager;

        private Dictionary<int, int> _audioResources; // audioId 2 resourceId
        private ResourceContext _resourceContext;

        public LevelStateBuilder(LevelStateSettings settings, 
            TextureRegistry textureRegistry, ResourceManager resourceManager)
        {
            _settings = settings;
            _textureRegistry = textureRegistry;
            _resourceManager = resourceManager;
            
            _audioResources = new Dictionary<int, int>();
            _resourceContext = new ResourceContext(Application.streamingAssetsPath);

            // Build Textures itself
            for (var i = 0; i < _settings.TexturePresets.Count; i++)
                _textureRegistry.Register(i, _settings.TexturePresets[i]);
        }
        public void Dispose()
        {
            UnloadAllResources();
            _textureRegistry.Dispose();
            _resourceManager.Dispose();
        }

        public async UniTask LoadResourcesAsync(Level srcLevel)
        {
            foreach (var track in srcLevel.Audio.Tracks)
            {
                var resourceId = await LoadAudioAsync(track);
                _audioResources.Add(track.AudioId, resourceId);
            }
        }
        public void UnloadAllResources()
        {
            foreach (var resourceId in _audioResources.Values)
                _resourceManager.Unload(resourceId);
        }

        public void Build(Level srcLevel, ref LevelState dstLevel)
        {
            var framerate = srcLevel.Settings.Framerate;

            InitIds(srcLevel, ref dstLevel.Ids);
            InitObjects(srcLevel, ref dstLevel.Objects);
            InitTextureObjects(srcLevel, ref dstLevel.TextureObjects);
            InitEffectObjects(srcLevel, ref dstLevel.EffectObjects);
            
            BuildSettings(srcLevel, ref dstLevel.Settings);
            BuildThemes(srcLevel, ref dstLevel.Themes, framerate);
            BuildCamera(srcLevel, ref dstLevel.Camera, framerate);
            BuildObjects(srcLevel, ref dstLevel, framerate);
            
            InitBuildAudio(srcLevel, ref dstLevel.Audio, ref dstLevel.Ids, framerate);
        }

        private void BuildSettings(Level srcLevel, ref SettingsGroup settingsGroup)
        {
            var framerate = srcLevel.Settings.Framerate;
            var seed = srcLevel.Settings.Seed;

            settingsGroup.Framerate = framerate;
            settingsGroup.Noise = new FastNoise(seed);
        }

        private void InitIds(Level srcLevel, ref IdsGroup idsGroup)
        {
            var instanceCount = srcLevel.Game.Objects.Count;
            idsGroup.Frame2Id = new NativeQuickIntervalTree<int, int>(instanceCount, Allocator.Persistent);
            idsGroup.Audio2Id = new NativeQuickIntervalTree<int, int>(instanceCount, Allocator.Persistent);
            idsGroup.Id2ParentId = new NativeHashMap<int, int>(instanceCount, Allocator.Persistent);
        }
        
        private void BuildThemes(Level srcLevel, ref ThemesGroup themesGroup, int framerate)
        {
            var themesCapacity = math.max(srcLevel.Game.Themes.Count, 2);
            var themeKeysCapacity = math.max(srcLevel.Game.Events.Themes.Count, 4);
            
            themesGroup.Matrices = new NativeList<ThemeMatrix>(themesCapacity, Allocator.Persistent);
            themesGroup.Keyframes = new NativeList<ThemeState>(themeKeysCapacity, Allocator.Persistent);
            
            foreach (var theme in srcLevel.Game.Themes)
                themesGroup.Matrices.Add(new ThemeMatrix(theme));
            foreach (var themeKeyframe in srcLevel.Game.Events.Themes)
                themesGroup.Keyframes.Add(new ThemeState(themeKeyframe, framerate));
        }

        private void BuildCamera(Level srcLevel, ref CameraGroup cameraGroup, int framerate)
        {
            const int cameraKeyframeCapacity = 16;
            var posCapacity = math.max(srcLevel.Game.CameraEvents.Pos.Count, cameraKeyframeCapacity);
            var rotCapacity = math.max(srcLevel.Game.CameraEvents.Rot.Count, cameraKeyframeCapacity);
            var shakeCapacity = math.max(srcLevel.Game.CameraEvents.Shake.Count, cameraKeyframeCapacity);
            var zoomCapacity = math.max(srcLevel.Game.CameraEvents.Zoom.Count, cameraKeyframeCapacity);

            cameraGroup.ScreenLimit = new ScreenLimitState(srcLevel.Settings.ScreenLimit);
            cameraGroup.Pos = new NativeList<PosState>(posCapacity, Allocator.Persistent);
            cameraGroup.Rot = new NativeList<RotState>(rotCapacity, Allocator.Persistent);
            cameraGroup.Shake = new NativeList<ShakeState>(shakeCapacity, Allocator.Persistent);
            cameraGroup.Zoom = new NativeList<ZoomState>(zoomCapacity, Allocator.Persistent);
            
            foreach (var pos in srcLevel.Game.CameraEvents.Pos)
                cameraGroup.Pos.Add(new PosState(pos, framerate));
            foreach (var rot in srcLevel.Game.CameraEvents.Rot)
                cameraGroup.Rot.Add(new RotState(rot, framerate));
            foreach (var shake in srcLevel.Game.CameraEvents.Shake)
                cameraGroup.Shake.Add(new ShakeState(shake, framerate));
            foreach (var zoom in srcLevel.Game.CameraEvents.Zoom)
                cameraGroup.Zoom.Add(new ZoomState(zoom, framerate));
        }

        private void InitObjects(Level srcLevel, ref ObjectsGroup objects)
        {
            const int keyframesCapacity = 4;
            var instanceCount = srcLevel.Game.Objects.Count;
            
            objects.Instances = new NativeHashMap<int, InstanceState>(instanceCount, Allocator.Persistent);
            objects.PosStates = new NativeListedHashMap<int, PosState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            objects.RotStates = new NativeListedHashMap<int, RotState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            objects.ScaStates = new NativeListedHashMap<int, ScaState>(instanceCount, keyframesCapacity, Allocator.Persistent);
        }
        private void InitTextureObjects(Level srcLevel, ref TextureObjectsGroup textureObjects)
        {
            const int keyframesCapacity = 4;
            var instanceCount = srcLevel.Game.Objects.Count;
            
            textureObjects.TextureInstances = new NativeHashMap<int, TextureInstanceState>(instanceCount, Allocator.Persistent);
            textureObjects.ClrStates = new NativeListedHashMap<int, ClrState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            textureObjects.TextureIndex2MaterialId = new NativeList<int>(_settings.TexturePresets.Count, Allocator.Persistent);
            
            foreach (var texturePreset in _settings.TexturePresets)
            {
                var batchMaterialID = _textureRegistry.GetBatchMaterialID(texturePreset);
                textureObjects.TextureIndex2MaterialId.Add((int)batchMaterialID.value);
            }
        }
        private void InitEffectObjects(Level srcLevel, ref EffectObjectsGroup effectObjects)
        {
            var instanceCount = srcLevel.Game.Objects.Count;
            
            effectObjects.EffectInstances = new NativeHashMap<int, EffectInstance>(instanceCount, Allocator.Persistent);
            effectObjects.UserPropertyIds = new NativeArray<int>(EffectGameStatic.UserPropertyCountToAlloc, Allocator.Persistent);

            for (var i = 0; i < EffectGameStatic.UserPropertyCount; i++)
            {
                effectObjects.UserPropertyIds[i] = EffectGameStatic.UserProperties[i].ShaderID;
            }
        }
        
        private void BuildObjects(Level srcLevel, ref LevelState dstLevel, int framerate)
        {
            var instanceCount = srcLevel.Game.Objects.Count;
            
            for (var i = 0; i < instanceCount; i++)
            {
                var obj = srcLevel.Game.Objects[i];

                dstLevel.Ids.Frame2Id.Add(obj.StartFrame, obj.EndFrame, obj.ObjectId);
                dstLevel.Ids.Id2ParentId[obj.ObjectId] = obj.ParentObjectId;
                
                var objectType = ObjectType.Object;
                switch (obj)
                {
                    case TextureObject textureObject:
                        AddTextureObject(textureObject, ref dstLevel.TextureObjects, framerate);
                        objectType = ObjectType.Texture;
                        break;
                    case EffectObject effectObject:
                        AddEffectObject(effectObject, ref dstLevel.EffectObjects, framerate);
                        objectType = ObjectType.Effect;
                        break;
                    case TextObject textObject:
                        break;
                }
                
                var objectInstance = new InstanceState(obj, objectType, framerate);
                dstLevel.Objects.Instances.Add(obj.ObjectId, objectInstance);

                var pos = obj.Pos.Select(pos => new PosState(pos, framerate));
                var rot = obj.Rot.Select(rot => new RotState(rot, framerate));
                var sca = obj.Sca.Select(sca => new ScaState(sca, framerate));
                
                dstLevel.Objects.PosStates.AddRange(obj.ObjectId, pos, obj.Pos.Count);
                dstLevel.Objects.RotStates.AddRange(obj.ObjectId, rot, obj.Rot.Count);
                dstLevel.Objects.ScaStates.AddRange(obj.ObjectId, sca, obj.Sca.Count);
            }
            
            dstLevel.Ids.Frame2Id.Build(); // must call everytime when change ids tree
        }

        private void AddTextureObject(TextureObject textureObject, ref TextureObjectsGroup textureObjects, int framerate)
        {
            var textureInstance = new TextureInstanceState(textureObject, _settings);
            textureObjects.TextureInstances.Add(textureObject.ObjectId, textureInstance);

            var clr = textureObject.Clr.Select(clr => new ClrState(clr, framerate));
            textureObjects.ClrStates.AddRange(textureObject.ObjectId, clr, textureObject.Clr.Count);
        }

        private void AddEffectObject(EffectObject effectObject, ref EffectObjectsGroup effectObjects, int framerate)
        {
            var effectInstance = new EffectInstance(effectObject, _settings, framerate);
            effectObjects.EffectInstances.Add(effectObject.ObjectId, effectInstance);
        }
        
        // TODO add prefab objects and makes this with "&this" and offsets technique
        
        private void InitBuildAudio(Level srcLevel, ref AudioGroup audio, ref IdsGroup idsGroup, int framerate)
        {
            const int keyframesCapacity = 4;
            var audioCount = srcLevel.Audio.Tracks.Count;
            
            audio.Instances = new NativeHashMap<int, AudioInstance>(audioCount, Allocator.Persistent);
            audio.EffectInstances = new NativeHashMap<int, AudioEffectsInstance>(audioCount, Allocator.Persistent);
            audio.VolumeStates = new NativeListedHashMap<int, FltState>(audioCount, keyframesCapacity, Allocator.Persistent);
            audio.StereoPanStates = new NativeListedHashMap<int, FltState>(audioCount, keyframesCapacity, Allocator.Persistent);

            for (var i = 0; i < audioCount; i++)
            {
                var track = srcLevel.Audio.Tracks[i];
                var resourceId = _audioResources.GetValueOrDefault(track.AudioId, ResourceStatic.UndefinedId);
                var trackInstance = new AudioInstance(track, resourceId, framerate);

                idsGroup.Audio2Id.Add(track.StartFrame, track.EndFrame, track.AudioId);
                audio.Instances.Add(track.AudioId, trackInstance);
                
                var volume = track.Effects.Volume.Select(flt => new FltState(flt, framerate));
                var stereoPan = track.Effects.StereoPan.Select(flt => new FltState(flt, framerate));
                
                audio.VolumeStates.AddRange(track.AudioId, volume, track.Effects.Volume.Count);
                audio.StereoPanStates.AddRange(track.AudioId, stereoPan, track.Effects.StereoPan.Count);

                if (track.Effects.Active)
                {
                    audio.EffectInstances.Add(track.AudioId, new AudioEffectsInstance(track.Effects));
                }
            }
            idsGroup.Audio2Id.Build();
        }

        private async UniTask<int> LoadAudioAsync(LevelTrack track)
        {
            foreach (var resourceKey in track.Sources)
            {
                var resourceId = await _resourceManager.Load(resourceKey, _resourceContext);
                if (resourceId != ResourceStatic.UndefinedId) return resourceId;
            }
            return ResourceStatic.UndefinedId;
        }

    }
}