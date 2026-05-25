using System.Collections.Generic;
using System.Linq;
using BH.SDK.Models;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Objects;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using Core.Extensions;
using Core.Models;
using Core.Models.Groups;
using Core.Models.Ids;
using Core.Models.Instances;
using Core.Models.Keyframes;
using Core.Models.Values;
using Core.Services;
using Core.Utils;
using Unity.Collections;
using Unity.Mathematics;
using vertoker.UnityIntervalTree.Native;
using Object = BH.SDK.Models.Objects.Object;
using Random = UnityEngine.Random;

namespace Core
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
            InitInframe(srcLevel, ref levelState.InframeInstances);
            
            BuildSettings(srcLevel, ref levelState.Settings);
            BuildThemes(srcLevel, ref levelState.Themes, framerate);
            BuildCamera(srcLevel, ref levelState.Camera, framerate);
            BuildObjects(srcLevel, ref levelState, framerate);
            
            InitBuildAudio(srcLevel, ref levelState.Audio, ref levelState.Ids, framerate);
            InitBuildColliders(srcLevel, ref levelState.Colliders);
        }

        public void AddInframeTexture(int objectId, int parentObjectId, Instance instance, TextureInstance textureInstance, 
            PosState pos, RotState rot, ScaState sca, ClrState clr, ref LevelState levelState)
        {
            levelState.Ids.InframeIds.Add(objectId);
            AddInstance(objectId, parentObjectId, instance, pos, rot, sca, ref levelState.Instances, ref levelState.Ids);
            AddTextureInstance(objectId, textureInstance, clr, ref levelState.TextureInstances);
        }
        public void AddInframeText(int objectId, int parentObjectId, Instance instance, TextInstance textInstance, 
            PosState pos, RotState rot, ScaState sca, 
            string text, ScaState size, ClrState clr, FloatKeyState fontSize, ref LevelState levelState)
        {
            levelState.Ids.InframeIds.Add(objectId);
            AddInstance(objectId, parentObjectId, instance, pos, rot, sca, ref levelState.Instances, ref levelState.Ids);
            AddTextInstance(objectId, textInstance, text, size, clr, fontSize, ref levelState.TextInstances);
        }
        public void RemoveInframeTexture(int objectId, ref LevelState levelState)
        {
            levelState.Ids.InframeIds.Remove(objectId);
            RemoveInstance(objectId, ref levelState.Instances, ref levelState.Ids);
            RemoveTextureInstance(objectId, ref levelState.TextureInstances);
        }
        public void RemoveInframeText(int objectId, ref LevelState levelState)
        {
            levelState.Ids.InframeIds.Remove(objectId);
            RemoveInstance(objectId, ref levelState.Instances, ref levelState.Ids);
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
            instances.PosStates = new NativeListedHashMap<int, PosState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            instances.RotStates = new NativeListedHashMap<int, RotState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            instances.ScaStates = new NativeListedHashMap<int, ScaState>(instanceCount, keyframesCapacity, Allocator.Persistent);
        }
        private void InitTextureObjects(Level srcLevel, ref TextureInstancesGroup textureInstances)
        {
            const int keyframesCapacity = 4;
            var instanceCount = srcLevel.Game.Objects.Count;
            
            textureInstances.TextureInstances = new NativeHashMap<int, TextureInstance>(instanceCount, Allocator.Persistent);
            textureInstances.ClrStates = new NativeListedHashMap<int, ClrState>(instanceCount, keyframesCapacity, Allocator.Persistent);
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
            textInstances.SizeStates = new NativeListedHashMap<int, ScaState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            textInstances.ClrStates = new NativeListedHashMap<int, ClrState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            textInstances.FontSizeStates = new NativeListedHashMap<int, FloatKeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
        }
        private void InitInframe(Level srcLevel, ref InframeInstancesGroup inframeInstancesGroup)
        {
            inframeInstancesGroup.TextureInstances = new NativeHashMap<int, TextureInstance>(64, Allocator.Persistent);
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
            cameraGroup.Pos = new NativeList<PosState>(posCapacity, Allocator.Persistent);
            cameraGroup.Rot = new NativeList<RotState>(rotCapacity, Allocator.Persistent);
            cameraGroup.Shake = new NativeList<ShakeState>(shakeCapacity, Allocator.Persistent);
            cameraGroup.Zoom = new NativeList<ZoomState>(zoomCapacity, Allocator.Persistent);
            
            foreach (var pos in srcLevel.Game.CameraEvents.Positions)
                cameraGroup.Pos.Add(new PosState(pos, framerate));
            foreach (var rot in srcLevel.Game.CameraEvents.Rotations)
                cameraGroup.Rot.Add(new RotState(rot, framerate));
            foreach (var shake in srcLevel.Game.CameraEvents.Shakes)
                cameraGroup.Shake.Add(new ShakeState(shake, framerate));
            foreach (var zoom in srcLevel.Game.CameraEvents.Zooms)
                cameraGroup.Zoom.Add(new ZoomState(zoom, framerate));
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
                    AddTextureObject(textureObject, ref levelState.TextureInstances, framerate);
                    objectType = ObjectType.Texture;
                    break;
                case EffectObject effectObject:
                    AddEffectObject(effectObject, ref levelState.EffectInstances, framerate);
                    objectType = ObjectType.Effect;
                    break;
                case TextObject textObject:
                    AddTextObject(textObject, ref levelState.TextInstances, framerate);
                    objectType = ObjectType.Text;
                    break;
            }
                
            var objectInstance = new Instance(obj, objectType, framerate);
            levelState.Instances.Instances.Add(obj.ObjectId, objectInstance);
            levelState.Ids.Id2ParentId[obj.ObjectId] = obj.ParentObjectId;

            var pos = obj.Positions.Select(pos => new PosState(pos, framerate));
            var rot = obj.Rotations.Select(rot => new RotState(rot, framerate));
            var sca = obj.Scales.Select(sca => new ScaState(sca, framerate));
                
            levelState.Instances.PosStates.AddRange(obj.ObjectId, pos, obj.Positions.Count);
            levelState.Instances.RotStates.AddRange(obj.ObjectId, rot, obj.Rotations.Count);
            levelState.Instances.ScaStates.AddRange(obj.ObjectId, sca, obj.Scales.Count);
        }

        private void AddTextureObject(TextureObject textureObject, ref TextureInstancesGroup textureInstances, int framerate)
        {
            var textureInstance = new TextureInstance(textureObject);
            textureInstances.TextureInstances.Add(textureObject.ObjectId, textureInstance);

            var clr = textureObject.Colors.Select(clr => new ClrState(clr, framerate));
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
            
            var sizes = textObject.Sizes.Select(size => new ScaState(size, framerate));
            textInstances.SizeStates.AddRange(textObject.ObjectId, sizes, textObject.Sizes.Count);
            
            var clr = textObject.Colors.Select(clr => new ClrState(clr, framerate));
            textInstances.ClrStates.AddRange(textObject.ObjectId, clr, textObject.Colors.Count);

            var fontSizes = textObject.FontSizes.Select(floatKey => new FloatKeyState(floatKey, framerate));
            textInstances.FontSizeStates.AddRange(textObject.ObjectId, fontSizes, textObject.FontSizes.Count);
        }
        
        #endregion

        #region Add

        private void AddInstance(int objectId, int parentObjectId, Instance objectInstance, 
            PosState pos, RotState rot, ScaState sca, ref InstancesGroup instances, ref IdsGroup ids)
        {
            instances.Instances.Add(objectId, objectInstance);
            ids.Id2ParentId[objectId] = parentObjectId;
            instances.PosStates.Add(objectId, pos);
            instances.RotStates.Add(objectId, rot);
            instances.ScaStates.Add(objectId, sca);
        }
        private void RemoveInstance(int objectId, ref InstancesGroup instances, ref IdsGroup ids)
        {
            instances.Instances.Remove(objectId);
            ids.Id2ParentId.Remove(objectId);
            instances.PosStates.Remove(objectId);
            instances.RotStates.Remove(objectId);
            instances.ScaStates.Remove(objectId);
        }
        
        private void AddTextureInstance(int objectId, TextureInstance textureInstance,
            ClrState clr, ref TextureInstancesGroup textureInstances)
        {
            textureInstances.TextureInstances.Add(objectId, textureInstance);
            textureInstances.ClrStates.Add(objectId, clr);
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
        
        private void AddTextInstance(int objectId, TextInstance textInstance,
            string text, ScaState size, ClrState clr, FloatKeyState fontSize, ref TextInstancesGroup textInstances)
        {
            textInstances.TextInstances.Add(objectId, textInstance);
            // skip _fontCharacterCache
            textInstances.Texts.Add(objectId, text.TruncateToFixedString<FixedString512Bytes>());
            
            textInstances.SizeStates.Add(objectId, size);
            textInstances.ClrStates.Add(objectId, clr);
            textInstances.FontSizeStates.Add(objectId, fontSize);
        }
        private void RemoveTextInstance(int objectId, ref TextInstancesGroup textInstances)
        {
            textInstances.TextInstances.Remove(objectId);
            textInstances.Texts.Remove(objectId);
            
            textInstances.SizeStates.Remove(objectId);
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