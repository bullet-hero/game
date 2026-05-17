using System;
using System.IO;
using BH.Shared.Logging;
using BHSDK.Models.Enum.Resources;
using Core.Services.Loaders;
using Core.Services.Registries;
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
        
        public ResourceManager(LevelStateSettings stateSettings)
        {
            _registry = new ResourceRegistry(stateSettings.ResourcePoolCapacity);
            _fileLoader = new FileResourceLoader(stateSettings.ResourceDefaultWebTimeout);
            _webLoader = new WebResourceLoader(stateSettings.ResourceDefaultWebTimeout);
            _addressableLoader = new AddressableResourceLoader(stateSettings.ResourcePoolCapacity);
        }
        public void Dispose()
        {
            foreach (var (resourceId, descriptor) in _registry.Descriptors)
                UnloadInternal(resourceId, descriptor);
            
            _registry.Dispose();
            _fileLoader.Dispose();
            _webLoader.Dispose();
            _addressableLoader.Dispose();
        }

        public async UniTask<int> Load(string uri, ResourceUriType uriType, ResourceType type, ResourceContext context)
        {
            switch (uriType)
            {
                case ResourceUriType.Undefined:
                {
                    BHLogger.LogWarning<ResourceManager>($"Can't load resource with undefined type, uri={uri}");
                    return ResourceStatic.UndefinedResourceId;
                }
                case ResourceUriType.RelativePath:
                {
                    var absolutePath = FileUtils.GetPath(context.BasePath, uri);
                    var obj = await _fileLoader.Load(absolutePath, type);
                    if (obj == null) return ResourceStatic.UndefinedResourceId;
                    
                    var resourceId = _registry.Add(uri, uriType, type, obj);
                    BHLogger.Log<ResourceManager>($"Load resourceId: {resourceId}, type: {type}, uriType: {uriType}, uri: {uri}");
                    return resourceId;
                }
                case ResourceUriType.AbsolutePath:
                {
                    var obj = await _fileLoader.Load(uri, type);
                    if (obj == null) return ResourceStatic.UndefinedResourceId;
                    
                    var resourceId = _registry.Add(uri, uriType, type, obj);
                    BHLogger.Log<ResourceManager>($"Load resourceId: {resourceId}, type: {type}, uriType: {uriType}, uri: {uri}");
                    return resourceId;
                }
                case ResourceUriType.DirectUrl:
                {
                    var obj = await _webLoader.Load(uri, type);
                    if (obj == null) return ResourceStatic.UndefinedResourceId;
                    
                    var resourceId = _registry.Add(uri, uriType, type, obj);
                    BHLogger.Log<ResourceManager>($"Load resourceId: {resourceId}, type: {type}, uriType: {uriType}, uri: {uri}");
                    return resourceId;
                }
                case ResourceUriType.AddressableKey:
                {
                    var obj = await _addressableLoader.Load(uri, type);
                    if (obj == null) return ResourceStatic.UndefinedResourceId;
                    
                    var resourceId = _registry.Add(uri, uriType, type, obj);
                    BHLogger.Log<ResourceManager>($"Load resourceId: {resourceId}, type: {type}, uriType: {uriType}, uri: {uri}");
                    return resourceId;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        public void Unload(int resourceId)
        {
            if (!_registry.Remove(resourceId, out var descriptor))
            {
                BHLogger.LogWarning<ResourceManager>($"Can't find resource {descriptor.UriType} in registry");
                return;
            }

            UnloadInternal(resourceId, descriptor);
        }

        private void UnloadInternal(int resourceId, ResourceDescriptor descriptor)
        {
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

            ResourceStatic.DestroyResource(descriptor);
            BHLogger.Log<ResourceManager>($"Unload resourceId: {resourceId}, type: {descriptor.Type}, " +
                                          $"uriType: {descriptor.UriType}, uri: {descriptor.Uri}");
        }

        public byte[] GetBytes(int resourceId) => (byte[])_registry.Get(resourceId);
        public string GetText(int resourceId) => (string)_registry.Get(resourceId);
        public Texture2D GetTexture(int resourceId) => (Texture2D)_registry.Get(resourceId);
        public AudioClip GetAudio(int resourceId) => (AudioClip)_registry.Get(resourceId);
        public UniTextFont GetFont(int resourceId) => (UniTextFont)_registry.Get(resourceId);
    }
}