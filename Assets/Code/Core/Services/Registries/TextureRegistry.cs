using System.Collections.Generic;
using BH.SDK.Models.Primitives.Resources;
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
        private readonly Dictionary<TextureResourceId, (BatchMaterialID, Texture, float4)> _indexes;
        private readonly Dictionary<BatchMaterialID, TextureResourceId> _batchId2Id;
        
        private readonly Material _templateMaterial;
        private readonly EntitiesGraphicsSystem _entitiesGraphicsSystem;
        
        public TextureResourceId GetTextureResourceId(BatchMaterialID batchMaterialId) => _batchId2Id[batchMaterialId];
        public BatchMaterialID GetBatchMaterialID(TextureResourceId textureResourceId) => _indexes[textureResourceId].Item1;
        public Texture GetTexture(TextureResourceId textureResourceId) => _indexes[textureResourceId].Item2;
        public float4 GetTextureUV(TextureResourceId textureResourceId) => _indexes[textureResourceId].Item3;
        
        public IReadOnlyDictionary<TextureResourceId, (BatchMaterialID, Texture, float4)> Indexes => _indexes;
        public IReadOnlyDictionary<BatchMaterialID, TextureResourceId> BatchId2Indexes => _batchId2Id;
        
        public TextureRegistry(Material templateMaterial, int initialCapacity = 16)
        {
            _indexes = new Dictionary<TextureResourceId, (BatchMaterialID, Texture, float4)>(initialCapacity);
            _batchId2Id = new Dictionary<BatchMaterialID, TextureResourceId>(initialCapacity);
            
            _templateMaterial = templateMaterial;
            
            var world = World.DefaultGameObjectInjectionWorld;
            _entitiesGraphicsSystem = world.GetOrCreateSystemManaged<EntitiesGraphicsSystem>();
        }

        public BatchMaterialID Register(TextureResourceId textureResourceId, Texture texture, float4 uv)
        {
            if (_indexes.TryGetValue(textureResourceId, out var content))
                return content.Item1;
            
            var material = new Material(_templateMaterial)
            {
                mainTexture = texture,
                mainTextureScale = new Vector2(uv.x, uv.y), // tilling - (x, y)
                mainTextureOffset = new Vector2(uv.z, uv.w), // offset - (z, w)
            };
            var batchMaterialId = _entitiesGraphicsSystem.RegisterMaterial(material);
            
            _indexes[textureResourceId] = (batchMaterialId, texture, uv);
            _batchId2Id[batchMaterialId] = textureResourceId;
            // Debug.Log($"hashCode: {texture.GetHashCode()}, batchMaterialId: {batchMaterialId.value}");
            
            return batchMaterialId;
        }
        public void Unregister(TextureResourceId textureResourceId)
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
                foreach (var (batchMaterialId, _, _) in _indexes.Values)
                    _entitiesGraphicsSystem.UnregisterMaterial(batchMaterialId);
            }
            
            _indexes.Clear();
            _batchId2Id.Clear();
        }
    }
}