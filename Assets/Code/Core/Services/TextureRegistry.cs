using System;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Core.Services
{
    public class TextureRegistry : IDisposable
    {
        private readonly Dictionary<Texture, (int, BatchMaterialID)> _textures;
        private readonly Dictionary<BatchMaterialID, Texture> _materialId2Texture;
        private readonly Dictionary<int, Texture> _index2Texture;
        
        private readonly Material _templateMaterial;
        private readonly EntitiesGraphicsSystem _entitiesGraphicsSystem;
        
        public int GetIndex(Texture2D texture) => _textures[texture].Item1;
        public BatchMaterialID GetBatchMaterialID(Texture2D texture) => _textures[texture].Item2;
        public Texture GetTexture(BatchMaterialID batchMaterialId) => _materialId2Texture[batchMaterialId];
        public Texture GetTexture(int index) => _index2Texture[index];
        
        public TextureRegistry(Material templateMaterial, int initialMaterialCapacity = 16)
        {
            _textures = new Dictionary<Texture, (int, BatchMaterialID)>(initialMaterialCapacity);
            _materialId2Texture = new Dictionary<BatchMaterialID, Texture>(initialMaterialCapacity);
            _index2Texture = new Dictionary<int, Texture>(initialMaterialCapacity);
            
            _templateMaterial = templateMaterial;
            
            var world = World.DefaultGameObjectInjectionWorld;
            _entitiesGraphicsSystem = world.GetOrCreateSystemManaged<EntitiesGraphicsSystem>();
        }
        public void Dispose() { }
        
        public BatchMaterialID Register(int index, Texture texture)
        {
            if (_textures.TryGetValue(texture, out var identifiers))
                return identifiers.Item2;
            
            var material = new Material(_templateMaterial) { mainTexture = texture };
            var batchMaterialId = _entitiesGraphicsSystem.RegisterMaterial(material);
            
            _textures[texture] = (index, batchMaterialId);
            _materialId2Texture[batchMaterialId] = texture;
            _index2Texture[index] = texture;
            // Debug.Log($"hashCode: {texture.GetHashCode()}, batchMaterialId: {batchMaterialId.value}");
            
            return batchMaterialId;
        }
        public void Unregister(int index)
        {
            if (!_index2Texture.TryGetValue(index, out var texture)) return;
            
            _textures.Remove(texture, out var identifiers);
            _entitiesGraphicsSystem.UnregisterMaterial(identifiers.Item2);
            _materialId2Texture.Remove(identifiers.Item2);
            _index2Texture.Remove(identifiers.Item1);
        }
        public void Unregister(BatchMaterialID batchMaterialId)
        {
            if (!_materialId2Texture.TryGetValue(batchMaterialId, out var texture)) return;
            
            _textures.Remove(texture, out var identifiers);
            _entitiesGraphicsSystem.UnregisterMaterial(identifiers.Item2);
            _materialId2Texture.Remove(identifiers.Item2);
            _index2Texture.Remove(identifiers.Item1);
        }
        public void Unregister(Texture texture)
        {
            if (!_textures.Remove(texture, out var identifiers)) return;
            
            _entitiesGraphicsSystem.UnregisterMaterial(identifiers.Item2);
            _materialId2Texture.Remove(identifiers.Item2);
            _index2Texture.Remove(identifiers.Item1);
        }
        public void Clear()
        {
            // foreach (var batchMaterialId in _texture2MaterialId.Values)
                // _entitiesGraphicsSystem.UnregisterMaterial(batchMaterialId);
            
            _textures.Clear();
            _materialId2Texture.Clear();
            _index2Texture.Clear();
        }
    }
}