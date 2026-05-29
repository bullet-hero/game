using System.Linq;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Ids;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Objects;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Mathematics;
using vertoker.UnityIntervalTree.Native;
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

            InitIds(srcLevel, ref levelState.Ids);
            InitObjects(srcLevel, ref levelState.Instances);
            InitTextureObjects(srcLevel, ref levelState.TextureInstances);
            InitEffectObjects(srcLevel, ref levelState.EffectInstances);
            InitTextObjects(srcLevel, ref levelState.TextInstances);
            
            BuildSettings(srcLevel, ref levelState.Settings);
            BuildThemes(srcLevel, ref levelState.Themes, framerate);
            BuildCamera(srcLevel, ref levelState.Camera, framerate);
            BuildObjects(srcLevel, ref levelState, framerate);
            
            InitBuildAudio(srcLevel, ref levelState.Audio, ref levelState.Ids, framerate);
            InitBuildColliders(srcLevel, ref levelState.Colliders);
        }

        public void AddInframeTexture(int objectId, int parentObjectId, Instance instance, TextureInstance textureInstance, 
            RectTransform2D transform, ColorKeyState colorKey, ref LevelState levelState)
        {
            levelState.Ids.InframeIds.Add(objectId);
            AddRectInstance(objectId, parentObjectId, instance, transform, ref levelState.Instances, ref levelState.Ids);
            AddTextureInstance(objectId, textureInstance, colorKey, ref levelState.TextureInstances);
        }
        public void AddInframeText(int objectId, int parentObjectId, Instance instance, TextInstance textInstance, 
            RectTransform2D transform, string text, ColorKeyState colorKey, FloatKeyState fontSize, ref LevelState levelState)
        {
            levelState.Ids.InframeIds.Add(objectId);
            AddRectInstance(objectId, parentObjectId, instance, transform, ref levelState.Instances, ref levelState.Ids);
            AddTextInstance(objectId, textInstance, text, colorKey, fontSize, ref levelState.TextInstances);
        }
        public void RemoveInframeTexture(int objectId, ref LevelState levelState)
        {
            levelState.Ids.InframeIds.Remove(objectId);
            RemoveRectInstance(objectId, ref levelState.Instances, ref levelState.Ids);
            RemoveTextureInstance(objectId, ref levelState.TextureInstances);
        }
        public void RemoveInframeText(int objectId, ref LevelState levelState)
        {
            levelState.Ids.InframeIds.Remove(objectId);
            RemoveRectInstance(objectId, ref levelState.Instances, ref levelState.Ids);
            RemoveTextInstance(objectId, ref levelState.TextInstances);
        }
        // No effects, no meaning to implement it

        #region Init
        
        private void InitIds(Level srcLevel, ref IdsGroup idsGroup)
        {
            var instanceCount = srcLevel.Game.Objects.Count;
            idsGroup.Frame2Id = new NativeQuickIntervalTree<int, int>(instanceCount, Allocator.Persistent);
            idsGroup.Audio2Id = new NativeQuickIntervalTree<int, int>(instanceCount, Allocator.Persistent);
            idsGroup.Id2ParentId = new NativeHashMap<int, int>(instanceCount, Allocator.Persistent);
            idsGroup.InframeIds = new NativeHashSet<int>(_resourceSettings.InframeCapacity, Allocator.Persistent);
        }

        private void InitObjects(Level srcLevel, ref InstancesGroup instances)
        {
            const int keyframesCapacity = 4;
            var instanceCount = srcLevel.Game.Objects.Count;
            
            instances.Instances = new NativeHashMap<int, Instance>(instanceCount, Allocator.Persistent);
            instances.Positions = new NativeListedHashMap<int, Float2KeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            instances.Layers = new NativeListedHashMap<int, IntKeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            instances.Rotations = new NativeListedHashMap<int, FloatKeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            instances.Scales = new NativeListedHashMap<int, Float2KeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            instances.Sizes = new NativeListedHashMap<int, Float2KeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            instances.AnchorsMin = new NativeListedHashMap<int, Float2KeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            instances.AnchorsMax = new NativeListedHashMap<int, Float2KeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            instances.Pivots = new NativeListedHashMap<int, Float2KeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
        }
        private void InitTextureObjects(Level srcLevel, ref TextureInstancesGroup textureInstances)
        {
            const int keyframesCapacity = 4;
            var instanceCount = srcLevel.Game.Objects.Count;
            
            textureInstances.TextureInstances = new NativeHashMap<int, TextureInstance>(instanceCount, Allocator.Persistent);
            textureInstances.ClrStates = new NativeListedHashMap<int, ColorKeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            textureInstances.ResourceId2MaterialId = new NativeHashMap<int, int>(_gameResources.TexturePresets.Count, Allocator.Persistent);
            
            foreach (var (batchMaterialID, textureResourceId) in _registryManager.Textures.BatchId2Indexes)
            {
                textureInstances.ResourceId2MaterialId.Add(textureResourceId, (int)batchMaterialID.value);
            }
        }
        private void InitEffectObjects(Level srcLevel, ref EffectInstancesGroup effectInstances)
        {
            var instanceCount = srcLevel.Game.Objects.Count;
            
            effectInstances.EffectInstances = new NativeHashMap<int, EffectInstance>(instanceCount, Allocator.Persistent);
            effectInstances.UserPropertyIds = new NativeArray<int>(EffectGameStatic.UserPropertyCountToAlloc, Allocator.Persistent);

            for (var i = 0; i < EffectGameStatic.UserPropertyCount; i++)
            {
                effectInstances.UserPropertyIds[i] = EffectGameStatic.UserProperties[i].ShaderID;
            }
        }
        private void InitTextObjects(Level srcLevel, ref TextInstancesGroup textInstances)
        {
            const int keyframesCapacity = 4;
            var instanceCount = srcLevel.Game.Objects.Count;
            
            textInstances.TextInstances = new NativeHashMap<int, TextInstance>(instanceCount, Allocator.Persistent);
            textInstances.Texts = new NativeHashMap<int, FixedString512Bytes>(instanceCount, Allocator.Persistent);
            textInstances.ClrStates = new NativeListedHashMap<int, ColorKeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            textInstances.FontSizeStates = new NativeListedHashMap<int, FloatKeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
        }
        
        #endregion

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
                
            var objectType = ObjectType.Object;
            switch (obj)
            {
                case TextureObject textureObject:
                    AddRectObject(textureObject, ref levelState.Instances, framerate);
                    AddTextureObject(textureObject, ref levelState.TextureInstances, framerate);
                    objectType = ObjectType.Texture;
                    break;
                case EffectObject effectObject:
                    AddRectObject(effectObject, ref levelState.Instances, framerate);
                    AddEffectObject(effectObject, ref levelState.EffectInstances, framerate);
                    objectType = ObjectType.Effect;
                    break;
                case TextObject textObject:
                    AddRectObject(textObject, ref levelState.Instances, framerate);
                    AddTextObject(textObject, ref levelState.TextInstances, framerate);
                    objectType = ObjectType.Text;
                    break;
                case RectObject rectObject:
                    AddRectObject(rectObject, ref levelState.Instances, framerate);
                    objectType = ObjectType.RectObject;
                    break;
            }
            
            var objectInstance = new Instance(obj, objectType, framerate);
            levelState.Instances.Instances.Add(obj.ObjectId, objectInstance);
            levelState.Ids.Id2ParentId[obj.ObjectId] = obj.ParentObjectId;
        }
        
        private void AddRectObject(RectObject rectObject, ref InstancesGroup instances, int framerate)
        {
            var positions = rectObject.Positions.Select(key => new Float2KeyState(key, framerate));
            var layers = rectObject.Layers.Select(key => new IntKeyState(key, framerate));
            var rotations = rectObject.Rotations.Select(key => new FloatKeyState(key, framerate));
            var scales = rectObject.Scales.Select(key => new Float2KeyState(key, framerate));
            var sizes = rectObject.Sizes.Select(key => new Float2KeyState(key, framerate));
            var anchorsMin = rectObject.AnchorsMin.Select(key => new Float2KeyState(key, framerate));
            var anchorsMax = rectObject.AnchorsMax.Select(key => new Float2KeyState(key, framerate));
            var pivots = rectObject.Pivots.Select(key => new Float2KeyState(key, framerate));
            
            instances.Positions.AddRange(rectObject.ObjectId, positions, rectObject.Positions.Count);
            instances.Layers.AddRange(rectObject.ObjectId, layers, rectObject.Layers.Count);
            instances.Rotations.AddRange(rectObject.ObjectId, rotations, rectObject.Rotations.Count);
            instances.Scales.AddRange(rectObject.ObjectId, scales, rectObject.Scales.Count);
            instances.Sizes.AddRange(rectObject.ObjectId, sizes, rectObject.Sizes.Count);
            instances.AnchorsMin.AddRange(rectObject.ObjectId, anchorsMin, rectObject.AnchorsMin.Count);
            instances.AnchorsMax.AddRange(rectObject.ObjectId, anchorsMax, rectObject.AnchorsMax.Count);
            instances.Pivots.AddRange(rectObject.ObjectId, pivots, rectObject.Pivots.Count);
        }
        private void AddTextureObject(TextureObject textureObject, ref TextureInstancesGroup textureInstances, int framerate)
        {
            var textureInstance = new TextureInstance(textureObject);
            textureInstances.TextureInstances.Add(textureObject.ObjectId, textureInstance);

            var clr = textureObject.Colors.Select(clr => new ColorKeyState(clr, framerate));
            textureInstances.ClrStates.AddRange(textureObject.ObjectId, clr, textureObject.Colors.Count);
        }
        private void AddEffectObject(EffectObject effectObject, ref EffectInstancesGroup effectInstances, int framerate)
        {
            var effectInstance = new EffectInstance(effectObject, framerate);
            effectInstances.EffectInstances.Add(effectObject.ObjectId, effectInstance);
        }
        private void AddTextObject(TextObject textObject, ref TextInstancesGroup textInstances, int framerate)
        {
            var textInstance = new TextInstance(textObject);
            textInstances.TextInstances.Add(textObject.ObjectId, textInstance);
            
            var text = textObject.Text.ToStringItem();
            _fontCharacterCache.Add(textObject.FontResourceId, text);
            textInstances.Texts.Add(textObject.ObjectId, text.TruncateToFixedString<FixedString512Bytes>());
            
            var clr = textObject.Colors.Select(clr => new ColorKeyState(clr, framerate));
            textInstances.ClrStates.AddRange(textObject.ObjectId, clr, textObject.Colors.Count);

            var fontSizes = textObject.FontSizes.Select(floatKey => new FloatKeyState(floatKey, framerate));
            textInstances.FontSizeStates.AddRange(textObject.ObjectId, fontSizes, textObject.FontSizes.Count);
        }
        
        #endregion

        #region Add

        private void AddRectInstance(int objectId, int parentObjectId, Instance objectInstance, 
            RectTransform2D transform, ref InstancesGroup instances, ref IdsGroup ids)
        {
            instances.Instances.Add(objectId, objectInstance);
            ids.Id2ParentId[objectId] = parentObjectId;
            
            instances.Positions.Add(objectId, new Float2KeyState(transform.position));
            instances.Layers.Add(objectId, new IntKeyState((int)transform.layer));
            instances.Rotations.Add(objectId, new FloatKeyState(transform.rotation));
            instances.Scales.Add(objectId, new Float2KeyState(transform.scale));
            instances.Sizes.Add(objectId, new Float2KeyState(transform.size));
            instances.AnchorsMin.Add(objectId, new Float2KeyState(transform.anchorMin));
            instances.AnchorsMax.Add(objectId, new Float2KeyState(transform.anchorMax));
            instances.Pivots.Add(objectId, new Float2KeyState(transform.pivot));
        }
        private void RemoveRectInstance(int objectId, ref InstancesGroup instances, ref IdsGroup ids)
        {
            instances.Instances.Remove(objectId);
            ids.Id2ParentId.Remove(objectId);
            
            instances.Positions.Remove(objectId);
            instances.Layers.Remove(objectId);
            instances.Rotations.Remove(objectId);
            instances.Scales.Remove(objectId);
            instances.Sizes.Remove(objectId);
            instances.AnchorsMin.Remove(objectId);
            instances.AnchorsMax.Remove(objectId);
            instances.Pivots.Remove(objectId);
        }
        
        private void AddTextureInstance(int objectId, TextureInstance textureInstance,
            ColorKeyState colorKey, ref TextureInstancesGroup textureInstances)
        {
            textureInstances.TextureInstances.Add(objectId, textureInstance);
            textureInstances.ClrStates.Add(objectId, colorKey);
        }
        private void RemoveTextureInstance(int objectId, ref TextureInstancesGroup textureInstances)
        {
            textureInstances.TextureInstances.Remove(objectId);
            textureInstances.ClrStates.Remove(objectId);
        }
        
        private void AddEffectInstance(int objectId, EffectInstance effectInstance,
            ref EffectInstancesGroup effectInstances)
        {
            effectInstances.EffectInstances.Add(objectId, effectInstance);
        }
        private void RemoveEffectInstance(int objectId, ref EffectInstancesGroup effectInstances)
        {
            effectInstances.EffectInstances.Remove(objectId);
        }
        
        private void AddTextInstance(int objectId, TextInstance textInstance, string text,
            ColorKeyState colorKey, FloatKeyState fontSize, ref TextInstancesGroup textInstances)
        {
            textInstances.TextInstances.Add(objectId, textInstance);
            // skip _fontCharacterCache
            textInstances.Texts.Add(objectId, text.TruncateToFixedString<FixedString512Bytes>());
            
            textInstances.ClrStates.Add(objectId, colorKey);
            textInstances.FontSizeStates.Add(objectId, fontSize);
        }
        private void RemoveTextInstance(int objectId, ref TextInstancesGroup textInstances)
        {
            textInstances.TextInstances.Remove(objectId);
            textInstances.Texts.Remove(objectId);
            
            textInstances.ClrStates.Remove(objectId);
            textInstances.FontSizeStates.Remove(objectId);
        }

        #endregion
        
        #region Not sorted
        
        private void InitBuildAudio(Level srcLevel, ref AudioGroup audio, ref IdsGroup idsGroup, int framerate)
        {
            const int keyframesCapacity = 4;
            var audioCount = srcLevel.Audio.Tracks.Count;
            
            audio.Instances = new NativeHashMap<int, AudioInstance>(audioCount, Allocator.Persistent);
            audio.EffectInstances = new NativeHashMap<int, AudioEffectsInstance>(audioCount, Allocator.Persistent);
            audio.VolumeStates = new NativeListedHashMap<int, FloatKeyState>(audioCount, keyframesCapacity, Allocator.Persistent);
            audio.StereoPanStates = new NativeListedHashMap<int, FloatKeyState>(audioCount, keyframesCapacity, Allocator.Persistent);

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
        private void InitBuildColliders(Level srcLevel, ref ColliderGroup colliderGroup)
        {
            const int shapesCapacity = 16;
            var compositeShapesCapacity = _gameResources.CompositeShapes.Count + srcLevel.Resources.CompositeShapes.Count;
            
            colliderGroup.CompositeShapes = new NativeListedHashMap<ColliderId, TriangleColliderState>(compositeShapesCapacity, shapesCapacity, Allocator.Persistent);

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