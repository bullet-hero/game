using System.Linq;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Ids;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Objects;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Mathematics;
using Object = BH.SDK.Models.Objects.Object;
using Random = UnityEngine.Random;

namespace BH.Core
{
    public class LevelStateBuilder
    {
        private readonly GameResources _gameResources;
        private readonly ResourceSettings _resourceSettings;
        private readonly RegistryManager _registryManager;
        private readonly FontCharacterCache _fontCharacterCache;
        private readonly PrefabsResolver _prefabsResolver;

        public LevelStateBuilder(GameResources gameResources, ResourceSettings resourceSettings,
            RegistryManager registryManager, FontCharacterCache fontCharacterCache, PrefabsResolver prefabsResolver)
        {
            _gameResources = gameResources;
            _resourceSettings = resourceSettings;
            _registryManager = registryManager;
            _fontCharacterCache = fontCharacterCache;
            _prefabsResolver = prefabsResolver;
        }
        
        public void Build(Level srcLevel, ref LevelState levelState)
        {
            var framerate = srcLevel.Settings.Framerate;
            
            var instanceCount = srcLevel.Game.Objects.Count;
            var audioCount = srcLevel.Audio.Tracks.Count;
            var compositeShapeCount = _gameResources.CompositeShapes.Count
                                      + srcLevel.Resources.CompositeShapes.Count;
            const int keyframesCapacity = 4, shapesCapacity = 16;
            
            levelState.Ids = new IdsGroup(instanceCount, _resourceSettings.InframeCapacity);
            levelState.Instances = new InstancesGroup(instanceCount, keyframesCapacity);
            levelState.TextureInstances = new TextureInstancesGroup(instanceCount, keyframesCapacity,
                _gameResources.TexturePresets.Count, _registryManager.Textures);
            levelState.EffectInstances = new EffectInstancesGroup(instanceCount);
            levelState.TextInstances = new TextInstancesGroup(instanceCount, keyframesCapacity);
            
            levelState.Audio = new AudioGroup(audioCount, keyframesCapacity);
            levelState.Colliders = new ColliderGroup(compositeShapeCount, shapesCapacity);
            
            BuildSettings(srcLevel, ref levelState.Settings);
            BuildThemes(srcLevel, ref levelState.Themes, framerate);
            BuildCamera(srcLevel, ref levelState.Camera, framerate);
            BuildObjects(srcLevel, ref levelState, framerate);
            
            BuildAudio(srcLevel, ref levelState.Audio, ref levelState.Ids, framerate);
            BuildColliders(srcLevel, ref levelState.Colliders);
        }

        public void AddInframeRect(int objectId, int parentObjectId, bool visible, 
            RectTransform2D transform, ref LevelState levelState)
        {
            var instance = new Instance(visible, ObjectType.RectObject);
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.Instances.AddInframe(objectId, instance, transform);
        }
        public void AddInframeTexture(int objectId, int parentObjectId, bool visible, TextureInstance textureInstance, 
            RectTransform2D transform, ColorKeyState colorKey, ref LevelState levelState)
        {
            var instance = new Instance(visible, ObjectType.Texture);
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.Instances.AddInframe(objectId, instance, transform);
            levelState.TextureInstances.AddInframe(objectId, textureInstance, colorKey);
        }
        public void AddInframeEffect(int objectId, int parentObjectId, bool visible, FixedBitArray64 dirtyMask,
            EffectState effectState, RectTransform2D transform, ref LevelState levelState)
        {
            var instance = new Instance(visible, ObjectType.Effect);
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.Instances.AddInframe(objectId, instance, transform);
            levelState.EffectInstances.AddInframe(objectId, EffectInstance.Inframe, dirtyMask, effectState);
        }
        public void AddInframeText(int objectId, int parentObjectId, bool visible, TextInstance textInstance, 
            RectTransform2D transform, string text, ColorKeyState colorKey, FloatKeyState fontSize, ref LevelState levelState)
        {
            var instance = new Instance(visible, ObjectType.Text);
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.Instances.AddInframe(objectId, instance, transform);
            levelState.TextInstances.AddInframe(objectId, textInstance, text, colorKey, fontSize);
        }
        
        public void RemoveInframeRect(int objectId, ref LevelState levelState)
        {
            levelState.Ids.RemoveInframe(objectId);
            levelState.Instances.Remove(objectId);
        }
        public void RemoveInframeTexture(int objectId, ref LevelState levelState)
        {
            levelState.Ids.RemoveInframe(objectId);
            levelState.Instances.Remove(objectId);
            levelState.TextureInstances.Remove(objectId);
        }
        public void RemoveInframeEffect(int objectId, ref LevelState levelState)
        {
            levelState.Ids.RemoveInframe(objectId);
            levelState.Instances.Remove(objectId);
            levelState.EffectInstances.Remove(objectId);
        }
        public void RemoveInframeText(int objectId, ref LevelState levelState)
        {
            levelState.Ids.RemoveInframe(objectId);
            levelState.Instances.Remove(objectId);
            levelState.TextInstances.Remove(objectId);
        }
        
        #region Build
        
        private void BuildSettings(Level srcLevel, ref SettingsGroup settingsGroup)
        {
            var framerate = srcLevel.Settings.Framerate;
            var seed = Random.Range(int.MinValue, int.MaxValue);

            settingsGroup.Framerate = framerate;
            settingsGroup.Noise = new FastNoise(seed);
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
            var posCapacity = math.max(srcLevel.Game.CameraEvents.Positions.Count, cameraKeyframeCapacity);
            var rotCapacity = math.max(srcLevel.Game.CameraEvents.Rotations.Count, cameraKeyframeCapacity);
            var shakeCapacity = math.max(srcLevel.Game.CameraEvents.Shakes.Count, cameraKeyframeCapacity);
            var zoomCapacity = math.max(srcLevel.Game.CameraEvents.Zooms.Count, cameraKeyframeCapacity);

            cameraGroup.ScreenLimit = new ScreenLimitState(srcLevel.Settings.ScreenLimit);
            cameraGroup.Positions = new NativeList<Float2KeyState>(posCapacity, Allocator.Persistent);
            cameraGroup.Rotations = new NativeList<FloatKeyState>(rotCapacity, Allocator.Persistent);
            cameraGroup.Zooms = new NativeList<FloatKeyState>(zoomCapacity, Allocator.Persistent);
            cameraGroup.Pivots = new NativeList<Float2KeyState>(zoomCapacity, Allocator.Persistent);
            cameraGroup.Shakes = new NativeList<ShakeState>(shakeCapacity, Allocator.Persistent);
            
            foreach (var posKey in srcLevel.Game.CameraEvents.Positions)
                cameraGroup.Positions.Add(new Float2KeyState(posKey, framerate));
            foreach (var rotKey in srcLevel.Game.CameraEvents.Rotations)
                cameraGroup.Rotations.Add(new FloatKeyState(rotKey, framerate));
            foreach (var zoomKey in srcLevel.Game.CameraEvents.Zooms)
                cameraGroup.Zooms.Add(new FloatKeyState(zoomKey, framerate));
            foreach (var pivotKey in srcLevel.Game.CameraEvents.Pivots)
                cameraGroup.Pivots.Add(new Float2KeyState(pivotKey, framerate));
            foreach (var shakeKey in srcLevel.Game.CameraEvents.Shakes)
                cameraGroup.Shakes.Add(new ShakeState(shakeKey, framerate));
        }
        
        private void BuildObjects(Level srcLevel, ref LevelState levelState, int framerate)
        {
            // Objects
            foreach (var obj in srcLevel.Game.Objects)
                BuildObject(obj, ref levelState, framerate);
            
            // Prefab objects
            var prefabObjects = _prefabsResolver.ResolvePrefabs(srcLevel.Game);
            foreach (var prefabObject in prefabObjects.Values)
                BuildObject(prefabObject, ref levelState, framerate);
            _prefabsResolver.Release(prefabObjects);
            
            levelState.Ids.Frame2Id.Build(); // must call everytime when change ids tree
        }
        private void BuildObject(Object obj, ref LevelState levelState, int framerate)
        {
            levelState.Ids.Frame2Id.Add(obj.StartFrame, obj.EndFrame, obj.ObjectId);
            levelState.Ids.Id2ParentId[obj.ObjectId] = obj.ParentObjectId;
                
            switch (obj)
            {
                case TextureObject textureObject:
                    levelState.Instances.AddDefault(textureObject, ObjectType.Texture, framerate);
                    levelState.TextureInstances.AddDefault(textureObject, framerate);
                    break;
                case EffectObject effectObject:
                    levelState.Instances.AddDefault(effectObject, ObjectType.Effect, framerate);
                    levelState.EffectInstances.Add(effectObject, framerate);
                    break;
                case TextObject textObject:
                    levelState.Instances.AddDefault(textObject, ObjectType.Text, framerate);
                    levelState.TextInstances.Add(textObject, framerate, _fontCharacterCache);
                    break;
                case RectObject rectObject:
                    levelState.Instances.AddDefault(rectObject, ObjectType.RectObject, framerate);
                    break;
            }
        }
        
        #endregion
        
        #region Not sorted
        
        private void BuildAudio(Level srcLevel, ref AudioGroup audio, ref IdsGroup idsGroup, int framerate)
        {
            var audioCount = srcLevel.Audio.Tracks.Count;
            
            for (var i = 0; i < audioCount; i++)
            {
                var track = srcLevel.Audio.Tracks[i];
                var trackInstance = new AudioInstance(track, framerate);

                idsGroup.Audio2Id.Add(track.StartFrame, track.EndFrame, track.AudioId);
                audio.Instances.Add(track.AudioId, trackInstance);
                
                var volume = track.Effects.Volumes.Select(flt => new FloatKeyState(flt, framerate));
                var stereoPan = track.Effects.StereoPans.Select(flt => new FloatKeyState(flt, framerate));
                
                audio.VolumeStates.AddRange(track.AudioId, volume, track.Effects.Volumes.Count);
                audio.StereoPanStates.AddRange(track.AudioId, stereoPan, track.Effects.StereoPans.Count);

                if (track.Effects.Active)
                {
                    audio.EffectInstances.Add(track.AudioId, new AudioEffectsInstance(track.Effects));
                }
            }
            idsGroup.Audio2Id.Build();
        }
        private void BuildColliders(Level srcLevel, ref ColliderGroup colliderGroup)
        {
            foreach (var compositeShape in _gameResources.CompositeShapes)
            {
                colliderGroup.CompositeShapes.AddRange(new ColliderId(compositeShape.ColliderId),
                    compositeShape.Triangles, compositeShape.Triangles.Count);
            }

            foreach (var compositeShape in srcLevel.Resources.CompositeShapes)
            {
                var compositeShapeState = 
                    compositeShape.Triangles.Select(shape => new TriangleColliderState(shape));
                
                colliderGroup.CompositeShapes.AddRange(new ColliderId(compositeShape.ColliderId),
                    compositeShapeState, compositeShape.Triangles.Count);
            }
        }
        
        #endregion
    }
}