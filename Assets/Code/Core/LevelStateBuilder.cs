using System;
using System.Linq;
using BH.Shared;
using BH.Shared.Collections;
using BHSDK.Models;
using BHSDK.Models.Objects;
using Core.Models;
using Core.Models.Groups;
using Core.Models.Keyframes;
using Core.Models.Objects;
using Core.Models.Values;
using Core.Services;
using Unity.Collections;
using Unity.Mathematics;
using vertoker.UnityIntervalTree.Native;

namespace Core
{
    public class LevelStateBuilder : IDisposable
    {
        private readonly LevelStateSettings _settings;
        private readonly BatchMaterialRegistry _batchMaterialRegistry;

        public LevelStateBuilder(LevelStateSettings settings, BatchMaterialRegistry batchMaterialRegistry)
        {
            _settings = settings;
            _batchMaterialRegistry = batchMaterialRegistry;
            
            // Build Textures itself
            foreach (var texturePreset in _settings.TexturePresets)
                _batchMaterialRegistry.Register(texturePreset);
        }
        public void Dispose()
        {
            // foreach (var texturePreset in _settings.TexturePresets)
                // _batchMaterialRegistry.Unregister(texturePreset);
        }

        public void Build(Level srcLevel, ref LevelState dstLevel)
        {
            var framerate = srcLevel.Settings.Framerate;
            
            BuildSettings(srcLevel, ref dstLevel.Settings);
            BuildIds(srcLevel, ref dstLevel.Ids);
            BuildThemes(srcLevel, ref dstLevel.Themes, framerate);
            BuildCamera(srcLevel, ref dstLevel.Camera, framerate);

            BuildObjects(srcLevel, ref dstLevel.Objects, framerate);
            BuildTextureObjects(srcLevel, ref dstLevel.TextureObjects, framerate);
        }

        private void BuildSettings(Level srcLevel, ref SettingsGroup settingsGroup)
        {
            var framerate = srcLevel.Settings.Framerate;
            var seed = srcLevel.Settings.Seed;

            settingsGroup.Framerate = framerate;
            settingsGroup.Noise = new FastNoise(seed);
        }

        private void BuildIds(Level srcLevel, ref IdsGroup idsGroup)
        {
            var instanceCount = srcLevel.Game.Objects.Count;
            idsGroup.Frame2Id = new NativeQuickIntervalTree<int, int>(instanceCount, Allocator.Persistent);
            idsGroup.Id2ParentId = new NativeHashMap<int, int>(instanceCount, Allocator.Persistent);
            
            for (var i = 0; i < instanceCount; i++)
            {
                var obj = srcLevel.Game.Objects[i];
                
                idsGroup.Frame2Id.Add(obj.StartFrame, obj.EndFrame, obj.ObjectId);
                idsGroup.Id2ParentId[obj.ObjectId] = obj.ParentObjectId;
            }
            
            idsGroup.Frame2Id.Build(); // must call everytime when change ids tree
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

        private void BuildObjects(Level srcLevel, ref ObjectsGroup objectsGroup, int framerate)
        {
            const int keyframesCapacity = 2;
            var instanceCount = srcLevel.Game.Objects.Count;
            
            objectsGroup.Instances = new NativeHashMap<int, InstanceState>(instanceCount, Allocator.Persistent);
            objectsGroup.PosStates = new NativeListedHashMap<int, PosState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            objectsGroup.RotStates = new NativeListedHashMap<int, RotState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            objectsGroup.ScaStates = new NativeListedHashMap<int, ScaState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            
            for (var i = 0; i < instanceCount; i++)
            {
                var obj = srcLevel.Game.Objects[i];
                
                var objectInstance = new InstanceState(obj);
                objectsGroup.Instances.Add(obj.ObjectId, objectInstance);

                var pos = obj.Pos.Select(pos => new PosState(pos, framerate));
                var rot = obj.Rot.Select(rot => new RotState(rot, framerate));
                var sca = obj.Sca.Select(sca => new ScaState(sca, framerate));
                
                objectsGroup.PosStates.AddRange(obj.ObjectId, pos, obj.Pos.Count);
                objectsGroup.RotStates.AddRange(obj.ObjectId, rot, obj.Rot.Count);
                objectsGroup.ScaStates.AddRange(obj.ObjectId, sca, obj.Sca.Count);
            }
        }

        private void BuildTextureObjects(Level srcLevel, ref TextureObjectsGroup textureObjectsGroup, int framerate)
        {
            const int keyframesCapacity = 2;
            var instanceCount = srcLevel.Game.Objects.Count;
            
            textureObjectsGroup.TextureInstances = new NativeHashMap<int, TextureInstanceState>(instanceCount, Allocator.Persistent);
            textureObjectsGroup.ClrStates = new NativeListedHashMap<int, ClrState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            textureObjectsGroup.TextureIndex2MaterialId = new NativeList<int>(_settings.TexturePresets.Count, Allocator.Persistent);
            
            for (var i = 0; i < instanceCount; i++)
            {
                var obj = srcLevel.Game.Objects[i];
                if (obj is not TextureObject textureObject) continue;
                
                var textureObjectInstance = new TextureInstanceState(textureObject, _settings);
                textureObjectsGroup.TextureInstances.Add(obj.ObjectId, textureObjectInstance);

                var clr = textureObject.Clr.Select(clr => new ClrState(clr, framerate));
                
                textureObjectsGroup.ClrStates.AddRange(obj.ObjectId, clr, textureObject.Clr.Count);
            }
            
            foreach (var texturePreset in _settings.TexturePresets)
            {
                var batchMaterialID = _batchMaterialRegistry.Get(texturePreset);
                textureObjectsGroup.TextureIndex2MaterialId.Add((int)batchMaterialID.value);
            }
        }
        
        // TODO add prefab objects
    }
}