using System;
using System.Threading;
using BH.Shared.Logging;
using BHSDK.Models;
using BHSDK.Models.Enum.Resources;
using BHSDK.Models.Resources;
using Core.Services.Loaders;
using Core.Services.Registries;
using Core.Utils;
using Cysharp.Threading.Tasks;
using LightSide;
using UnityEngine;

namespace Core.Services
{
    public readonly struct ResourceContext : IEquatable<ResourceContext>
    {
        public readonly string IdentifierDirectory;

        public ResourceContext(string identifierDirectory)
        {
            IdentifierDirectory = identifierDirectory;
        }

        public bool Equals(ResourceContext other) => IdentifierDirectory == other.IdentifierDirectory;
        public override bool Equals(object obj) => obj is ResourceContext other && Equals(other);
        public override int GetHashCode() => IdentifierDirectory != null ? IdentifierDirectory.GetHashCode() : 0;
    }
    
    public class ResourceManager : IDisposable
    {
        private readonly ResourceRegistry _registry;
        private readonly FileResourceLoader _fileLoader;
        private readonly WebResourceLoader _webLoader;
        private readonly AddressableResourceLoader _addressableLoader;
        
        public ResourceManager(ResourceSettings resourceSettings)
        {
            _registry = new ResourceRegistry(resourceSettings.ResourcePoolCapacity);
            _fileLoader = new FileResourceLoader(resourceSettings.ResourceDefaultWebTimeout);
            _webLoader = new WebResourceLoader(resourceSettings.ResourceDefaultWebTimeout);
            _addressableLoader = new AddressableResourceLoader(resourceSettings.ResourcePoolCapacity);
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

        /// <summary>
        /// Load resource, works with everything
        /// </summary>
        /// <param name="uri">Path to the resource (depended on types)</param>
        /// <param name="uriType">Type of loading, define how uri will be used</param>
        /// <param name="type">Type of resource, define how loaded data will be interpretended</param>
        /// <param name="context">Some additional info for some options</param>
        /// <param name="token">Cancel loading when you want</param>
        /// <returns>Return resourceId (> 0), otherwise return 0 as not loaded resource</returns>
        public async UniTask<int> Load(string uri, ResourceUriType uriType, ResourceType type, 
            ResourceContext context = default, CancellationToken token = new())
        {
            switch (uriType)
            {
                case ResourceUriType.Undefined:
                {
                    BHLogger.LogWarning<ResourceManager>($"Can't load resource with undefined type, uri={uri}");
                    return Resource.UninitializedId;
                }
                case ResourceUriType.LevelPath: // TODO may not work because no context for level folder
                {
                    if (string.IsNullOrWhiteSpace(context.IdentifierDirectory))
                    {
                        BHLogger.LogWarning<ResourceManager>($"Can't load LevelPath with not initialized IdentifierDirectory, uri={uri}");
                        return Resource.UninitializedId;
                    }
                    var absolutePath = PathUtils.GetPath(BasePathType.PersistentData,
                        FileNames.LevelDirectory, context.IdentifierDirectory, uri);
                    
                    var obj = await _fileLoader.Load(absolutePath, type, token);
                    if (obj == null) return Resource.UninitializedId;
                    
                    var resourceId = _registry.Add(uri, uriType, type, obj);
                    BHLogger.Log<ResourceManager>($"Load resourceId: {resourceId}, type: {type}, uriType: {uriType}, uri: {uri}");
                    return resourceId;
                }
                case ResourceUriType.AbsolutePath:
                {
                    var obj = await _fileLoader.Load(uri, type, token);
                    if (obj == null) return Resource.UninitializedId;
                    
                    var resourceId = _registry.Add(uri, uriType, type, obj);
                    BHLogger.Log<ResourceManager>($"Load resourceId: {resourceId}, type: {type}, uriType: {uriType}, uri: {uri}");
                    return resourceId;
                }
                case ResourceUriType.DirectUrl:
                {
                    var obj = await _webLoader.Load(uri, type, token);
                    if (obj == null) return Resource.UninitializedId;
                    
                    var resourceId = _registry.Add(uri, uriType, type, obj);
                    BHLogger.Log<ResourceManager>($"Load resourceId: {resourceId}, type: {type}, uriType: {uriType}, uri: {uri}");
                    return resourceId;
                }
                case ResourceUriType.AddressableKey:
                {
                    var obj = await _addressableLoader.Load(uri, type, token);
                    if (obj == null) return Resource.UninitializedId;
                    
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
                case ResourceUriType.LevelPath:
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