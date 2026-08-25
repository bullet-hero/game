using System;
using System.Threading;
using BH.Core.Models;
using BH.Core.Models.Primitives;
using BH.Core.Services.Loaders;
using BH.Core.Services.Registries;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Rules;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using LightSide;
using UnityEngine;

namespace BH.Core.Services
{
    public class ResourceManager : IDisposable
    {
        private readonly ResourceRegistry _registry;
        private readonly FileResourceLoader _fileLoader;
        private readonly WebResourceLoader _webLoader;
        private readonly AddressableResourceLoader _addressableLoader;

        // Two sources, and the split is the one this whole layer follows: the POOL CAPACITY is an
        // engine reserve nobody outside this repo can reason about and stays on the project asset,
        // while the fetch TIMEOUT is the player's own - a phone on a bad connection wants a longer
        // one - and comes off the live UserSettings.General group. The two loaders take that group
        // rather than a number so a change applies to the next request; see their own headers.
        public ResourceManager(ResourceSettings resourceSettings, GeneralSettings generalSettings)
        {
            _registry = new ResourceRegistry(resourceSettings.ResourcePoolCapacity);
            _fileLoader = new FileResourceLoader(generalSettings);
            _webLoader = new WebResourceLoader(generalSettings);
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
        public async UniTask<ResourceId> Load(string uri, ResourceUriType uriType, ResourceType type,
            ResourceContext context = default, CancellationToken token = new())
        {
            switch (uriType)
            {
                case ResourceUriType.Undefined:
                {
                    BHLogger.LogWarning<ResourceManager>($"Can't load resource with undefined type, uri={uri}");
                    return ResourceId.Null;
                }
                case ResourceUriType.LevelPath:
                {
                    if (string.IsNullOrWhiteSpace(context.IdentifierDirectory))
                    {
                        BHLogger.LogWarning<ResourceManager>(
                            $"Can't load LevelPath with not initialized IdentifierDirectory, uri={uri}");
                        return ResourceId.Null;
                    }

                    var absolutePath = PathUtils.GetPath(BasePathType.PersistentData,
                        FileNames.LevelDirectory, context.IdentifierDirectory, uri);

                    var obj = await _fileLoader.Load(absolutePath, type, context, token);
                    if (obj == null) return ResourceId.Null;

                    var resourceId = _registry.Add(uri, uriType, type, obj);
                    BHLogger.Log<ResourceManager>(
                        $"Load resourceId: {resourceId}, type: {type}, uriType: {uriType}, uri: {uri}");
                    return resourceId;
                }
                case ResourceUriType.AbsolutePath:
                {
                    var obj = await _fileLoader.Load(uri, type, context, token);
                    if (obj == null) return ResourceId.Null;

                    var resourceId = _registry.Add(uri, uriType, type, obj);
                    BHLogger.Log<ResourceManager>(
                        $"Load resourceId: {resourceId}, type: {type}, uriType: {uriType}, uri: {uri}");
                    return resourceId;
                }
                case ResourceUriType.DirectUrl:
                {
                    var obj = await _webLoader.Load(uri, type, context, token);
                    if (obj == null) return ResourceId.Null;

                    var resourceId = _registry.Add(uri, uriType, type, obj);
                    BHLogger.Log<ResourceManager>(
                        $"Load resourceId: {resourceId}, type: {type}, uriType: {uriType}, uri: {uri}");
                    return resourceId;
                }
                case ResourceUriType.AddressableKey:
                {
                    var obj = await _addressableLoader.Load(uri, type, context, token);
                    if (obj == null) return ResourceId.Null;

                    var resourceId = _registry.Add(uri, uriType, type, obj);
                    BHLogger.Log<ResourceManager>(
                        $"Load resourceId: {resourceId}, type: {type}, uriType: {uriType}, uri: {uri}");
                    return resourceId;
                }
                case ResourceUriType.StreamingAssets:
                {
                    var absolutePath = string.IsNullOrEmpty(context.IdentifierDirectory)
                        ? PathUtils.GetPath(BasePathType.StreamingAssets, uri)
                        : PathUtils.GetPath(BasePathType.StreamingAssets, context.IdentifierDirectory, uri);

                    var obj = await _fileLoader.Load(absolutePath, type, context, token);
                    if (obj == null) return ResourceId.Null;

                    var resourceId = _registry.Add(uri, uriType, type, obj);
                    BHLogger.Log<ResourceManager>(
                        $"Load resourceId: {resourceId}, type: {type}, uriType: {uriType}, uri: {uri}");
                    return resourceId;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public void Unload(ResourceId resourceId)
        {
            if (!_registry.Remove(resourceId, out var descriptor))
            {
                BHLogger.LogWarning<ResourceManager>($"Can't find resource {descriptor.UriType} in registry");
                return;
            }

            UnloadInternal(resourceId, descriptor);
        }

        private void UnloadInternal(ResourceId resourceId, ResourceDescriptor descriptor)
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
                case ResourceUriType.StreamingAssets:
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
                default: throw new ArgumentOutOfRangeException();
            }

            ResourceUtils.DestroyResource(descriptor);
            BHLogger.Log<ResourceManager>($"Unload resourceId: {resourceId}, type: {descriptor.Type}, " +
                                          $"uriType: {descriptor.UriType}, uri: {descriptor.Uri}");
        }

        public byte[] GetBytes(ResourceId resourceId) => (byte[])_registry.Get(resourceId);
        public string GetText(ResourceId resourceId) => (string)_registry.Get(resourceId);
        public Texture2D GetTexture(ResourceId resourceId) => (Texture2D)_registry.Get(resourceId);
        public AudioClip GetAudio(ResourceId resourceId) => (AudioClip)_registry.Get(resourceId);
        public UniTextFont GetFont(ResourceId resourceId) => (UniTextFont)_registry.Get(resourceId);

        public ResourceDescriptor GetDescriptor(ResourceId resourceId) => _registry.GetDescriptor(resourceId);
        public string GetUri(ResourceId resourceId) => _registry.GetUri(resourceId);
        public ResourceUriType GetUriType(ResourceId resourceId) => _registry.GetUriType(resourceId);
        public ResourceType GetType(ResourceId resourceId) => _registry.GetType(resourceId);
    }
}