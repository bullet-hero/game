using System;
using System.IO;
using BHSDK.Models.Base;
using BHSDK.Models.Enum.Resources;
using Core.Services.Loaders;
using Cysharp.Threading.Tasks;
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

        public async UniTask<bool> Load(ResourceKey resourceKey, ResourceContext context)
        {
            switch (resourceKey.UriType)
            {
                case ResourceUriType.Undefined:
                {
                    Debug.LogWarning($"Can't load resource with undefined type, uri={resourceKey.Uri}");
                    return false;
                }
                case ResourceUriType.RelativePath:
                {
                    var absolutePath = Path.Combine(context.BasePath, resourceKey.Uri);
                    var obj = await _fileLoader.Load(absolutePath, resourceKey.Type);
                    if (obj == null) return false;
                    _registry.Add(resourceKey, obj);
                    return true;
                }
                case ResourceUriType.AbsolutePath:
                {
                    var obj = await _fileLoader.Load(resourceKey.Uri, resourceKey.Type);
                    if (obj == null) return false;
                    _registry.Add(resourceKey, obj);
                    return true;
                }
                case ResourceUriType.DirectUrl:
                {
                    var obj = await _webLoader.Load(resourceKey.Uri, resourceKey.Type);
                    if (obj == null) return false;
                    _registry.Add(resourceKey, obj);
                    return true;
                }
                case ResourceUriType.AddressableKey:
                {
                    var obj = await _addressableLoader.Load(resourceKey.Uri, resourceKey.Type);
                    if (obj == null) return false;
                    _registry.Add(resourceKey, obj);
                    return true;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        public void Unload(ResourceKey resourceKey)
        {
            if (!_registry.Remove(resourceKey))
            {
                Debug.LogWarning($"Can't find resource {resourceKey.Uri} in registry");
                return;
            }
            
            switch (resourceKey.UriType)
            {
                case ResourceUriType.Undefined:
                {
                    // Nothing to unload
                    break;
                }
                case ResourceUriType.RelativePath:
                case ResourceUriType.AbsolutePath:
                {
                    _fileLoader.Unload(resourceKey);
                    break;
                }
                case ResourceUriType.DirectUrl:
                {
                    _webLoader.Unload(resourceKey);
                    break;
                }
                case ResourceUriType.AddressableKey:
                {
                    _addressableLoader.Unload(resourceKey);
                    break;
                }
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public byte[] GetBytes(ResourceKey resourceKey) => (byte[])_registry.Get(resourceKey);
        public string GetText(ResourceKey resourceKey) => (string)_registry.Get(resourceKey);
        public Texture2D GetTexture(ResourceKey resourceKey) => (Texture2D)_registry.Get(resourceKey);
        public AudioClip GetAudio(ResourceKey resourceKey) => (AudioClip)_registry.Get(resourceKey);
        public Font GetFont(ResourceKey resourceKey) => (Font)_registry.Get(resourceKey);
    }
}