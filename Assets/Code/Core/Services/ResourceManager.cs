using System;
using System.IO;
using BHSDK.Models.Base;
using BHSDK.Models.Enum.Resources;
using Core.Services.Loaders;
using Core.Utils;
using Cysharp.Threading.Tasks;
using LightSide;
using UnityEngine;

namespace Core.Services
{
    public class ResourceManager : IDisposable
    {
        private readonly ResourceRegistry _registry;
        private readonly FileResourceLoader _fileLoader;
        private readonly WebResourceLoader _webLoader;
        private readonly AddressableResourceLoader _addressableLoader;
        
        public ResourceManager(int initialCapacity = 16)
        {
            _registry = new ResourceRegistry(initialCapacity);
            _fileLoader = new FileResourceLoader();
            _webLoader = new WebResourceLoader();
            _addressableLoader = new AddressableResourceLoader(initialCapacity);
        }
        public void Dispose()
        {
            _registry.Dispose();
            _fileLoader.Dispose();
            _webLoader.Dispose();
            _addressableLoader.Dispose();
        }

        public async UniTask<int> Load(ResourceKey resourceKey, ResourceContext context)
        {
            switch (resourceKey.UriType)
            {
                case ResourceUriType.Undefined:
                {
                    Debug.LogWarning($"Can't load resource with undefined type, uri={resourceKey.Uri}");
                    return ResourceStatic.UndefinedId;
                }
                case ResourceUriType.RelativePath:
                {
                    var absolutePath = Path.Combine(context.BasePath, resourceKey.Uri);
                    var obj = await _fileLoader.Load(absolutePath, resourceKey.Type);
                    if (obj == null) return ResourceStatic.UndefinedId;
                    
                    var resourceId = _registry.Add(resourceKey, obj);
                    return resourceId;
                }
                case ResourceUriType.AbsolutePath:
                {
                    var obj = await _fileLoader.Load(resourceKey.Uri, resourceKey.Type);
                    if (obj == null) return ResourceStatic.UndefinedId;
                    
                    var resourceId = _registry.Add(resourceKey, obj);
                    return resourceId;
                }
                case ResourceUriType.DirectUrl:
                {
                    var obj = await _webLoader.Load(resourceKey.Uri, resourceKey.Type);
                    if (obj == null) return ResourceStatic.UndefinedId;
                    
                    var resourceId = _registry.Add(resourceKey, obj);
                    return resourceId;
                }
                case ResourceUriType.AddressableKey:
                {
                    var obj = await _addressableLoader.Load(resourceKey.Uri, resourceKey.Type);
                    if (obj == null) return ResourceStatic.UndefinedId;
                    
                    var resourceId = _registry.Add(resourceKey, obj);
                    return resourceId;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        public void Unload(int resourceId)
        {
            if (!_registry.Remove(resourceId, out var descriptor))
            {
                Debug.LogWarning($"Can't find resource {descriptor.UriType} in registry");
                return;
            }
            
            switch (descriptor.UriType)
            {
                case ResourceUriType.Undefined:
                {
                    // Nothing to unload
                    break;
                }
                case ResourceUriType.RelativePath:
                case ResourceUriType.AbsolutePath:
                {
                    _fileLoader.Unload(descriptor);
                    break;
                }
                case ResourceUriType.DirectUrl:
                {
                    _webLoader.Unload(descriptor);
                    break;
                }
                case ResourceUriType.AddressableKey:
                {
                    _addressableLoader.Unload(descriptor);
                    break;
                }
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public byte[] GetBytes(int resourceId) => (byte[])_registry.Get(resourceId);
        public string GetText(int resourceId) => (string)_registry.Get(resourceId);
        public Texture2D GetTexture(int resourceId) => (Texture2D)_registry.Get(resourceId);
        public AudioClip GetAudio(int resourceId) => (AudioClip)_registry.Get(resourceId);
        public UniTextFontStack GetFontStack(int resourceId) => (UniTextFontStack)_registry.Get(resourceId);
    }
}