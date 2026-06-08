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

            levelState.Settings = new SettingsGroup(srcLevel.Settings);
            levelState.Ids = new IdsGroup(instanceCount, _resourceSettings.InframeCapacity);
            levelState.Themes = new ThemesGroup(srcLevel.Game.Themes, srcLevel.Game.Events.Themes, framerate);
            levelState.Camera = new CameraGroup(srcLevel.Game.CameraEvents, srcLevel.Settings.ScreenLimit, framerate);
            levelState.Player = new PlayerGroup(srcLevel.Game.PlayerEvents, framerate);
            
            levelState.Instances = new InstancesGroup(instanceCount, keyframesCapacity);
            levelState.TextureInstances = new TextureInstancesGroup(instanceCount, keyframesCapacity,
                _gameResources.TexturePresets.Count, _registryManager.Textures);
            levelState.EffectInstances = new EffectInstancesGroup(instanceCount);
            levelState.TextInstances = new TextInstancesGroup(instanceCount, keyframesCapacity);
            
            levelState.Audio = new AudioGroup(audioCount, keyframesCapacity);
            levelState.Colliders = new ColliderGroup(compositeShapeCount, shapesCapacity);
            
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
            EffectState effectState, RectTransform2D transform, TimeData timeData, ref LevelState levelState)
        {
            var instance = new Instance(visible, ObjectType.Effect);
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.Instances.AddInframe(objectId, instance, transform);
            levelState.EffectInstances.AddInframe(objectId, EffectInstance.GetInframe(timeData), dirtyMask, effectState);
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
            
            levelState.Ids.RebuildObjects();
        }
        private void BuildObject(Object obj, ref LevelState levelState, int framerate)
        {
            levelState.Ids.AddDefault(obj.ObjectId, obj.ParentObjectId, obj.StartFrame, obj.EndFrame);
                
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
        
        private void BuildAudio(Level srcLevel, ref AudioGroup audioGroup, ref IdsGroup idsGroup, int framerate)
        {
            foreach (var track in srcLevel.Audio.Tracks)
            {
                idsGroup.AddAudio(track.AudioId, track.StartFrame, track.EndFrame);
                audioGroup.Add(track, framerate);
            }
            idsGroup.RebuildAudios();
        }
        private void BuildColliders(Level srcLevel, ref ColliderGroup colliderGroup)
        {
            foreach (var compositeShape in _gameResources.CompositeShapes)
            {
                colliderGroup.Add(compositeShape.ColliderId, compositeShape.Triangles, compositeShape.Triangles.Count);
            }

            foreach (var compositeShape in srcLevel.Resources.CompositeShapes)
            {
                var compositeShapeState = 
                    compositeShape.Triangles.Select(shape => new TriangleColliderState(shape));
                
                colliderGroup.Add(compositeShape.ColliderId, compositeShapeState, compositeShape.Triangles.Count);
            }
        }
        
        #endregion
    }
}