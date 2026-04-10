using System;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace BH.Player.Controllers
{
    public class BatchMaterialRegistry : IDisposable
    {
        private readonly Dictionary<Texture, BatchMaterialID> _texture2MaterialId;
        private readonly Dictionary<BatchMaterialID, Texture> _materialId2Texture;
        
        private readonly Material _templateMaterial;
        private readonly EntitiesGraphicsSystem _entitiesGraphicsSystem;
        
        public IReadOnlyDictionary<Texture, BatchMaterialID> TextureMaterialId => _texture2MaterialId;
        public IReadOnlyDictionary<BatchMaterialID, Texture> MaterialId2Texture => _materialId2Texture;
        
        public BatchMaterialID Get(Texture2D texture) => _texture2MaterialId[texture];
        public Texture Get(BatchMaterialID batchMaterialId) => _materialId2Texture[batchMaterialId];
        
        public BatchMaterialRegistry(Material templateMaterial, int initialMaterialCapacity = 16)
        {
            _texture2MaterialId = new Dictionary<Texture, BatchMaterialID>(initialMaterialCapacity);
            _materialId2Texture = new Dictionary<BatchMaterialID, Texture>(initialMaterialCapacity);
            
            _templateMaterial = templateMaterial;
            
            var world = World.DefaultGameObjectInjectionWorld;
            _entitiesGraphicsSystem = world.GetOrCreateSystemManaged<EntitiesGraphicsSystem>();
        }
        
        public BatchMaterialID Register(Texture texture)
        {
            if (_texture2MaterialId.TryGetValue(texture, out var batchMaterialId))
                return batchMaterialId;
            
            var material = new Material(_templateMaterial) { mainTexture = texture };
            batchMaterialId = _entitiesGraphicsSystem.RegisterMaterial(material);
            
            _texture2MaterialId[texture] = batchMaterialId;
            _materialId2Texture[batchMaterialId] = texture;
            // Debug.Log($"hashCode: {texture.GetHashCode()}, batchMaterialId: {batchMaterialId.value}");
            
            return batchMaterialId;
        }
        public void Unregister(BatchMaterialID batchMaterialId)
        {
            if (!_materialId2Texture.TryGetValue(batchMaterialId, out var texture)) return;
            
            _entitiesGraphicsSystem.UnregisterMaterial(batchMaterialId);
            _materialId2Texture.Remove(batchMaterialId);
            _texture2MaterialId.Remove(texture);
        }
        public void Unregister(Texture texture)
        {
            if (!_texture2MaterialId.TryGetValue(texture, out var batchMaterialId)) return;
            
            _entitiesGraphicsSystem.UnregisterMaterial(batchMaterialId);
            _materialId2Texture.Remove(batchMaterialId);
            _texture2MaterialId.Remove(texture);
        }
        public void Clear()
        {
            // foreach (var batchMaterialId in _texture2MaterialId.Values)
                // _entitiesGraphicsSystem.UnregisterMaterial(batchMaterialId);
            
            _materialId2Texture.Clear();
            _texture2MaterialId.Clear();
        }

        public void Dispose()
        {
            // TODO release managed resources here
        }
    }
}