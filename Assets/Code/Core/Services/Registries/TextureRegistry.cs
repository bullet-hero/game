using System.Collections.Generic;
using BH.Shared;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace BH.Core.Services.Registries
{
    public class TextureRegistry
    {
        private readonly Dictionary<int, (BatchMaterialID, Texture)> _indexes;
        private readonly Dictionary<BatchMaterialID, int> _batchId2Id;
        
        private readonly Material _templateMaterial;
        private readonly EntitiesGraphicsSystem _entitiesGraphicsSystem;
        
        public int GetTextureResourceId(BatchMaterialID batchMaterialId) => _batchId2Id[batchMaterialId];
        public BatchMaterialID GetBatchMaterialID(int textureResourceId) => _indexes[textureResourceId].Item1;
        public Texture GetTexture(int textureResourceId) => _indexes[textureResourceId].Item2;
        
        public IReadOnlyDictionary<int, (BatchMaterialID, Texture)> Indexes => _indexes;
        public IReadOnlyDictionary<BatchMaterialID, int> BatchId2Indexes => _batchId2Id;
        
        public TextureRegistry(Material templateMaterial, int initialCapacity = 16)
        {
            _indexes = new Dictionary<int, (BatchMaterialID, Texture)>(initialCapacity);
            _batchId2Id = new Dictionary<BatchMaterialID, int>(initialCapacity);
            
            _templateMaterial = templateMaterial;
            
            var world = World.DefaultGameObjectInjectionWorld;
            _entitiesGraphicsSystem = world.GetOrCreateSystemManaged<EntitiesGraphicsSystem>();
        }

        public BatchMaterialID Register(int textureResourceId, Texture texture)
        {
            return Register(textureResourceId, texture, defaults.uv);
        }
        public BatchMaterialID Register(int textureResourceId, Texture texture, float4 uv)
        {
            if (_indexes.TryGetValue(textureResourceId, out var content))
                return content.Item1;
            
            var material = new Material(_templateMaterial)
            {
                mainTexture = texture,
                mainTextureOffset = new Vector2(uv.x, uv.y),
                mainTextureScale = new Vector2(uv.z, uv.w),
            };
            var batchMaterialId = _entitiesGraphicsSystem.RegisterMaterial(material);
            
            _indexes[textureResourceId] = (batchMaterialId, texture);
            _batchId2Id[batchMaterialId] = textureResourceId;
            // Debug.Log($"hashCode: {texture.GetHashCode()}, batchMaterialId: {batchMaterialId.value}");
            
            return batchMaterialId;
        }
        public void Unregister(int textureResourceId)
        {
            if (!_indexes.Remove(textureResourceId, out var content)) return;
            
            if (_entitiesGraphicsSystem.World != null)
                _entitiesGraphicsSystem.UnregisterMaterial(content.Item1);
            _batchId2Id.Remove(content.Item1);
        }
        public void Unregister(BatchMaterialID batchMaterialId)
        {
            if (!_batchId2Id.Remove(batchMaterialId, out var textureResourceId)) return;

            if (_entitiesGraphicsSystem.World != null)
                _entitiesGraphicsSystem.UnregisterMaterial(batchMaterialId);
            _indexes.Remove(textureResourceId);
        }
        public void Clear()
        {
            if (_entitiesGraphicsSystem.World != null)
            {
                foreach (var (batchMaterialId, _) in _indexes.Values)
                    _entitiesGraphicsSystem.UnregisterMaterial(batchMaterialId);
            }
            
            _indexes.Clear();
            _batchId2Id.Clear();
        }
    }
}