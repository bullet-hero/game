using System.Collections.Generic;
using UnityEngine;

namespace BH.Shared
{
    public class TextureRegistry
    {
        private readonly Dictionary<int, int> _textureHashToIndex = new();
        private readonly List<Texture2D> _registeredTextures = new();
    
        public int RegisterTexture(Texture2D texture)
        {
            var hash = texture.GetHashCode();
            if (_textureHashToIndex.TryGetValue(hash, out var registerTexture))
                return registerTexture;
            
            var result = _registeredTextures.Count;
            _textureHashToIndex[hash] = result;
            _registeredTextures.Add(texture);
            
            // Здесь нужно также обновить Material в EntitiesGraphicsSystem через SetMaterialProperty
            
            return result;
        }
        public void UnregisterTexture(Texture2D texture)
        {
            _registeredTextures.Remove(texture);
            _textureHashToIndex.Remove(texture.GetHashCode());
        }
    
        public int GetTextureIndex(Texture2D texture)
        {
            var hash = texture.GetHashCode();
            return _textureHashToIndex.GetValueOrDefault(hash, -1);
        }
        public Texture GetTexture(int textureIndex)
        {
            if (textureIndex < 0 || textureIndex >= _registeredTextures.Count)
                return null;
            return _registeredTextures[textureIndex];
        }
    }
}