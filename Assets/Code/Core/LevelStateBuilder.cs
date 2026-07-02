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
using Unity.Mathematics;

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
            levelState = new LevelState(_resourceSettings, _gameResources, _registryManager.Textures);
        }
        public void AddLevel(Level srcLevel, ref LevelState levelState)
        {
            var framerate = srcLevel.Settings.Framerate;
            
            levelState.Settings.Set(srcLevel.Settings);
            levelState.Themes.Add(srcLevel.Game.Themes, srcLevel.Game.Events.Themes, framerate);
            levelState.Camera.Add(srcLevel.Game.CameraEvents, srcLevel.Settings.ScreenLimit, framerate);
            levelState.Player.Add(srcLevel.Game.PlayerEvents, framerate);
            
            levelState.TextureInstances.AddTextures(srcLevel.Resources, _registryManager.Textures);
            AddObjects(srcLevel, ref levelState, framerate);
            AddAudio(srcLevel, ref levelState.Audio, ref levelState.Ids, framerate);
            AddColliders(srcLevel, ref levelState.Colliders);
        }
        public void RemoveLevel(Level srcLevel, ref LevelState levelState)
        {
            if (srcLevel == null) return;
            if (!levelState.Initialized) return;
            
            RemoveColliders(ref levelState.Colliders);
            RemoveAudio(ref levelState.Audio, ref levelState.Ids);
            RemoveObjects(ref levelState);
            levelState.TextureInstances.RemoveTextures(srcLevel.Resources);
            
            levelState.Player.Clear();
            levelState.Camera.Clear();
            levelState.Themes.Clear();
            levelState.Settings.SetDefault();
        }

        public void AddInframe(int objectId, int parentObjectId, bool visible, 
            RectTransform2D transform, ref LevelState levelState)
        {
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.RectInstances.AddInframe(objectId, ObjectType.RectObject, visible, transform);
        }
        public void AddInframeTexture(int objectId, int parentObjectId, bool visible, TextureInstance textureInstance, 
            RectTransform2D transform, float4 color, ref LevelState levelState)
        {
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.RectInstances.AddInframe(objectId, ObjectType.TextureObject, visible, transform);
            levelState.TextureInstances.AddInframe(objectId, textureInstance, color, color);
        }
        public void AddInframeTexture(int objectId, int parentObjectId, bool visible, TextureInstance textureInstance, 
            RectTransform2D transform, float4 colorA, float4 colorB, ref LevelState levelState)
        {
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.RectInstances.AddInframe(objectId, ObjectType.TextureObject, visible, transform);
            levelState.TextureInstances.AddInframe(objectId, textureInstance, colorA, colorB);
        }
        public void AddInframeEffect(int objectId, int parentObjectId, bool visible, FixedBitArray64 dirtyMask,
            EffectState effectState, RectTransform2D transform, TimeData timeData, ref LevelState levelState)
        {
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.RectInstances.AddInframe(objectId, ObjectType.EffectObject, visible, transform);
            levelState.EffectInstances.AddInframe(objectId, EffectInstance.GetInframe(timeData), dirtyMask, effectState);
        }
        public void AddInframeText(int objectId, int parentObjectId, bool visible, TextInstance textInstance, 
            RectTransform2D transform, string text, float4 color, FloatKeyState fontSize, ref LevelState levelState)
        {
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.RectInstances.AddInframe(objectId, ObjectType.TextObject, visible, transform);
            levelState.TextInstances.AddInframe(objectId, textInstance, text, color, fontSize);
        }
        
        public void RemoveInframe(int objectId, ref LevelState levelState)
        {
            levelState.Ids.RemoveInframe(objectId);
            levelState.RectInstances.Remove(objectId);
        }
        public void RemoveInframeTexture(int objectId, ref LevelState levelState)
        {
            levelState.Ids.RemoveInframe(objectId);
            levelState.RectInstances.Remove(objectId);
            levelState.TextureInstances.Remove(objectId);
        }
        public void RemoveInframeEffect(int objectId, ref LevelState levelState)
        {
            levelState.Ids.RemoveInframe(objectId);
            levelState.RectInstances.Remove(objectId);
            levelState.EffectInstances.Remove(objectId);
        }
        public void RemoveInframeText(int objectId, ref LevelState levelState)
        {
            levelState.Ids.RemoveInframe(objectId);
            levelState.RectInstances.Remove(objectId);
            levelState.TextInstances.Remove(objectId);
        }
        
        public void AddObject(RectObject obj, ref LevelState levelState, int framerate)
        {
            levelState.Ids.AddDefault(obj.ObjectId, obj.ParentObjectId, obj.StartFrame, obj.EndFrame);
            switch (obj)
            {
                case TextureObject textureObject:
                    levelState.RectInstances.AddDefault(textureObject, ObjectType.TextureObject, framerate);
                    levelState.TextureInstances.AddDefault(textureObject, framerate);
                    break;
                case EffectObject effectObject:
                    levelState.RectInstances.AddDefault(effectObject, ObjectType.EffectObject, framerate);
                    levelState.EffectInstances.Add(effectObject, _registryManager.Textures, framerate);
                    break;
                case TextObject textObject:
                    levelState.RectInstances.AddDefault(textObject, ObjectType.TextObject, framerate);
                    levelState.TextInstances.AddDefault(textObject, framerate, _fontCharacterCache);
                    break;
                default:
                    levelState.RectInstances.AddDefault(obj, ObjectType.RectObject, framerate);
                    break;
            }
        }
        public void RemoveObject(int objectId, ref LevelState levelState)
        {
            switch (levelState.RectInstances.ObjectTypes[objectId])
            {
                case ObjectType.TextureObject:
                    levelState.RectInstances.Remove(objectId);
                    levelState.TextureInstances.Remove(objectId);
                    break;
                case ObjectType.EffectObject:
                    levelState.RectInstances.Remove(objectId);
                    levelState.EffectInstances.Remove(objectId);
                    break;
                case ObjectType.TextObject:
                    levelState.RectInstances.Remove(objectId);
                    levelState.TextInstances.Remove(objectId);
                    break;
                case ObjectType.RectObject:
                default:
                    levelState.RectInstances.Remove(objectId);
                    break;
            }
            levelState.Ids.RemoveDefault(objectId);
        }
        
        // Private
        
        private void AddObjects(Level srcLevel, ref LevelState levelState, int framerate)
        {
            // Objects
            foreach (var obj in srcLevel.Game.Objects.Values)
                AddObject(obj, ref levelState, framerate);
            
            // Prefab objects
            var prefabObjects = _prefabsResolver.ResolvePrefabs(srcLevel.Game);
            foreach (var prefabObject in prefabObjects.Values)
                AddObject(prefabObject, ref levelState, framerate);
            _prefabsResolver.Release(prefabObjects);
            
            levelState.Ids.RebuildObjects();
        }
        private void RemoveObjects(ref LevelState levelState)
        {
            var ids = levelState.Ids.Frame2Id.Values.ToArray();
            foreach (var objectId in ids)
                RemoveObject(objectId, ref levelState);
        }
        
        private void AddAudio(Level srcLevel, ref AudioGroup audioGroup, ref IdsGroup idsGroup, int framerate)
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
        
        private void AddColliders(Level srcLevel, ref ColliderGroup colliderGroup)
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