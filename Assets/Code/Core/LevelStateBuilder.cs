using System.Linq;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Objects;
using BH.Shared.Collections;
using BH.Shared.Transforms;
using Object = BH.SDK.Models.Objects.Object;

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

        public void Create(ref LevelState levelState)
        {
            levelState.Settings.SetDefault();
            levelState.Ids = new IdsGroup(_resourceSettings.InstancesCapacity, _resourceSettings.InframeCapacity, _resourceSettings.AudioCapacity);
            levelState.Themes = new ThemesGroup(_resourceSettings.ThemesCapacity, _resourceSettings.ThemeKeysCapacity);
            levelState.Camera = new CameraGroup(_resourceSettings.CameraKeysCapacity);
            levelState.Player = new PlayerGroup(_resourceSettings.PlayerKeysCapacity);
            
            levelState.Instances = new InstancesGroup(_resourceSettings.InstancesCapacity, _resourceSettings.InstanceKeysCapacity);
            levelState.TextureInstances = new TextureInstancesGroup(_resourceSettings.TextureInstancesCapacity,
                _resourceSettings.InstanceKeysCapacity, _gameResources.TexturePresets.Count);
            levelState.TextureInstances.AddTextures(_gameResources, _registryManager.Textures);
            levelState.EffectInstances = new EffectInstancesGroup(_resourceSettings.EffectInstancesCapacity);
            levelState.TextInstances = new TextInstancesGroup(_resourceSettings.TextInstancesCapacity, _resourceSettings.InstanceKeysCapacity);
            
            levelState.Audio = new AudioGroup(_resourceSettings.AudioCapacity, _resourceSettings.InstanceKeysCapacity);
            levelState.Colliders = new ColliderGroup(_resourceSettings.CompositeShapeCapacity, _resourceSettings.ShapeKeysCapacity);
        }
        public void AddLevel(Level srcLevel, ref LevelState levelState)
        {
            var framerate = srcLevel.Settings.Framerate;
            
            levelState.Settings.Set(srcLevel.Settings);
            levelState.Themes.Add(srcLevel.Game.Themes, srcLevel.Game.Events.Themes, framerate);
            levelState.Camera.Add(srcLevel.Game.CameraEvents, srcLevel.Settings.ScreenLimit, framerate);
            levelState.Player.Add(srcLevel.Game.PlayerEvents, framerate);
            
            levelState.TextureInstances.AddTextures(srcLevel.Resources, _registryManager.Textures);
            BuildObjects(srcLevel, ref levelState, framerate);
            BuildAudio(srcLevel, ref levelState.Audio, ref levelState.Ids, framerate);
            BuildColliders(srcLevel, ref levelState.Colliders);
        }
        public void RemoveLevel(Level srcLevel, ref LevelState levelState)
        {
            RemoveColliders(ref levelState.Colliders);
            RemoveAudio(ref levelState.Audio, ref levelState.Ids);
            RemoveObjects(ref levelState);
            levelState.TextureInstances.RemoveTextures(srcLevel.Resources);
            
            levelState.Player.Clear();
            levelState.Camera.Clear();
            levelState.Themes.Clear();
            levelState.Settings.SetDefault();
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
        
        // Private
        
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
                    levelState.TextInstances.AddDefault(textObject, framerate, _fontCharacterCache);
                    break;
                case RectObject rectObject:
                    levelState.Instances.AddDefault(rectObject, ObjectType.RectObject, framerate);
                    break;
            }
        }
        private void RemoveObjects(ref LevelState levelState)
        {
            foreach (var objectId in levelState.Ids.Frame2Id.Values)
            {
                var instance = levelState.Instances.Instances[objectId];
                
                switch (instance.type)
                {
                    case ObjectType.Texture:
                        levelState.Instances.Remove(objectId);
                        levelState.TextureInstances.Remove(objectId);
                        break;
                    case ObjectType.Effect:
                        levelState.Instances.Remove(objectId);
                        levelState.EffectInstances.Remove(objectId);
                        break;
                    case ObjectType.Text:
                        levelState.Instances.Remove(objectId);
                        levelState.TextInstances.Remove(objectId);
                        break;
                    case ObjectType.RectObject:
                        levelState.Instances.Remove(objectId);
                        break;
                }
            }
            levelState.Ids.ClearDefault();
        }
        
        private void BuildAudio(Level srcLevel, ref AudioGroup audioGroup, ref IdsGroup idsGroup, int framerate)
        {
            foreach (var track in srcLevel.Audio.Tracks)
            {
                idsGroup.AddAudio(track.AudioId, track.StartFrame, track.EndFrame);
                audioGroup.Add(track, framerate);
            }
            idsGroup.RebuildAudios();
        }
        private void RemoveAudio(ref AudioGroup audioGroup, ref IdsGroup idsGroup)
        {
            idsGroup.ClearAudio();
            audioGroup.Clear();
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
        private void RemoveColliders(ref ColliderGroup colliderGroup)
        {
            colliderGroup.Clear();
        }
    }
}