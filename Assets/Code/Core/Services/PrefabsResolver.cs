using System;
using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Game;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Resources;
using BH.SDK.Utils;
using BH.Shared.Utils;
using UnityEngine.Pool;

namespace BH.Core.Services
{
    public class PrefabsResolver
    {
        private readonly ObjectPool<RectObject> _objectPool;
        private readonly ObjectPool<TextureObject> _texturePool;
        private readonly ObjectPool<EffectObject> _effectPool;
        private readonly ObjectPool<TextObject> _textPool;
        
        private readonly ObjectPool<Dictionary<ObjectId, RectObject>> _results;
        private readonly ObjectPool<Dictionary<ObjectId, ObjectId>> _resolveIds;
        private readonly ObjectPool<Dictionary<ObjectId, Modification>> _resolveModifications;
        private readonly ObjectPool<Dictionary<PrefabId, Prefab>> _resolvePrefabs;

        public PrefabsResolver(ResourceSettings resourceSettings)
        {
            _objectPool = ObjectPoolFactory.CreateDefault<RectObject>(resourceSettings.Prefabs_PoolCapacity);
            _texturePool = ObjectPoolFactory.CreateDefault<TextureObject>(resourceSettings.Prefabs_PoolCapacity);
            _effectPool = ObjectPoolFactory.CreateDefault<EffectObject>(resourceSettings.Prefabs_PoolCapacity);
            _textPool = ObjectPoolFactory.CreateDefault<TextObject>(resourceSettings.Prefabs_PoolCapacity);
            
            const int one = 1;
            _results = ObjectPoolFactory.CreateDefault(
                () => new Dictionary<ObjectId, RectObject>(resourceSettings.Prefabs_ResultsPoolCapacity),
                null, dict => dict.Clear(), null, one);
            
            _resolveIds = ObjectPoolFactory.CreateDefault(
                () => new Dictionary<ObjectId, ObjectId>(resourceSettings.Prefabs_ResolveIdsPoolCapacity),
                null, dict => dict.Clear(), null,
                resourceSettings.Prefabs_MaxInheritanceLevel);
            
            _resolveModifications = ObjectPoolFactory.CreateDefault(
                () => new Dictionary<ObjectId, Modification>(resourceSettings.Prefabs_ResolveModificationsPoolCapacity),
                null, dict => dict.Clear(), null,
                resourceSettings.Prefabs_MaxInheritanceLevel);
            
            _resolvePrefabs = ObjectPoolFactory.CreateDefault(
                () => new Dictionary<PrefabId, Prefab>(resourceSettings.Prefabs_ResolvePrefabsPoolCapacity),
                null, dict => dict.Clear(), null, one);
        }

        public Dictionary<ObjectId, RectObject> ResolvePrefabs(Level level)
        {
            var objects = _results.Get();
            var prefabs = _resolvePrefabs.Get();
            foreach (var prefab in level.Resources.Prefabs.Values)
                prefabs.Add(prefab.PrefabId, prefab);

            // No process for srcGame.Objects because it works by default without prefab system
            ResolveRecursivePrefabs(objects, level.Game, prefabs);
            
            _resolvePrefabs.Release(prefabs);
            return objects;
        }
        private void ResolveRecursivePrefabs(Dictionary<ObjectId, RectObject> objects,
            IObjectScope objectScope, Dictionary<PrefabId, Prefab> prefabs)
        {
            foreach (var prefabObject in objectScope.PrefabObjects)
            {
                var nextIds = _resolveIds.Get();
                var nextModifications = _resolveModifications.Get();
                
                foreach (var modification in prefabObject.ObjectIds)
                    nextIds.Add(modification.PrevObjectId, modification.NextObjectId);
                foreach (var modification in prefabObject.Modifications)
                    nextModifications.Add(modification.ObjectId, modification);
                
                var prefab = prefabs[prefabObject.PrefabId];
                ResolveRecursiveScope(objects, prefab, prefabs, nextIds, nextModifications);
                
                _resolveIds.Release(nextIds);
                _resolveModifications.Release(nextModifications);
            }
        }
        private void ResolveRecursiveScope(Dictionary<ObjectId, RectObject> objects, IObjectScope objectScope,
            Dictionary<PrefabId, Prefab> prefabs, Dictionary<ObjectId, ObjectId> ids, Dictionary<ObjectId, Modification> modifications)
        {
            ResolveRecursivePrefabs(objects, objectScope, prefabs);

            if (objects.Count > 0)
            {
                // For already registered objects
                foreach (var prevObjectId in ids.Keys)
                {
                    if (objects.Remove(prevObjectId, out var obj))
                    {
                        UpdateIds(obj, ids);
                        objects.Add(obj.ObjectId, obj);
                    }
                }
            }
            // For new objects
            foreach (var obj in objectScope.Objects.Values)
            {
                var pooledObject = CreatePooledObject(obj);
                UpdateIds(pooledObject, ids);
                objects.Add(pooledObject.ObjectId, pooledObject);
            }
            // Apply modifications
            foreach (var modification in modifications.Values)
            {
                var nextObjectId = ids[modification.ObjectId];
                if (objects.TryGetValue(nextObjectId, out var obj))
                    obj.Apply(modification);
            }
        }

        private static void UpdateIds(RectObject obj, Dictionary<ObjectId, ObjectId> ids)
        {
            if (ids.TryGetValue(obj.ObjectId, out var nextObjectId)) 
                obj.ObjectId = nextObjectId;
            if (ids.TryGetValue(obj.ParentObjectId, out var nextParentObjectId))
                obj.ParentObjectId = nextParentObjectId;
        }
        private RectObject CreatePooledObject(RectObject srcObj)
        {
            // TODO optimize Update(), internally they call new() for some elements
            switch (srcObj.GetModelType())
            {
                case ObjectType.TextureObject:
                {
                    var textureSrc = (TextureObject)srcObj;
                    var textureObject = _texturePool.Get();
                    textureObject.Update(textureSrc);
                    return textureObject;
                }
                case ObjectType.EffectObject:
                {
                    var effectSrc = (EffectObject)srcObj;
                    var effectObject = _effectPool.Get();
                    effectObject.Update(effectSrc);
                    return effectObject;
                }
                case ObjectType.TextObject:
                {
                    var textSrc = (TextObject)srcObj;
                    var textObject = _textPool.Get();
                    textObject.Update(textSrc);
                    return textObject;
                }
                case ObjectType.RectObject:
                {
                    var obj = _objectPool.Get();
                    obj.Update(srcObj);
                    return obj;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        
        public void Release(Dictionary<ObjectId, RectObject> objects)
        {
            foreach (var obj in objects.Values)
            {
                switch (obj.GetModelType())
                {
                    case ObjectType.TextureObject:
                    {
                        _texturePool.Release((TextureObject)obj);
                        break;
                    }
                    case ObjectType.EffectObject:
                    {
                        _effectPool.Release((EffectObject)obj);
                        break;
                    }
                    case ObjectType.TextObject:
                    {
                        _textPool.Release((TextObject)obj);
                        break;
                    }
                    case ObjectType.RectObject:
                    {
                        _objectPool.Release(obj);
                        break;
                    }
                    default: throw new ArgumentOutOfRangeException();
                }
            }
            _results.Release(objects);
        }
    }
}