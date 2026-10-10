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

        // Pool capacity stays on the project asset; the fetch timeout is the player's, taken live as a
        // group so a change applies to the next request.
        public ResourceManager(ResourceSettings resourceSettings, GeneralSettings generalSettings)
        {
            _registry = new ResourceRegistry(resourceSettings.ResourcePoolCapacity);
            _fileLoader = new FileResourceLoader(generalSettings);
            _webLoader = new WebResourceLoader(generalSettings);
        }

        public void Dispose()
        {
            foreach (var (resourceId, descriptor) in _registry.Descriptors)
                UnloadInternal(resourceId, descriptor);

            _registry.Dispose();
            _fileLoader.Dispose();
            _webLoader.Dispose();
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
                    if (string.IsNullOrWhiteSpace(context.LevelBase))
                    {
                        BHLogger.LogWarning<ResourceManager>(
                            $"Can't load LevelPath with not initialized LevelBase, uri={uri}");
                        return ResourceId.Null;
                    }

                    // The base is already resolved: do not prefix persistentDataPath (breaks jar: bases on
                    // Android). CombineUri serves both shapes and refuses a rooted uri.
                    var absolutePath = ResourceUtils.CombineUri(context.LevelBase, uri);
                    if (absolutePath == null) return ResourceId.Null;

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
                case ResourceUriType.StreamingAssets:
                {
                    // Do not mix the context base in: it can already be a StreamingAssets uri.
                    var absolutePath = PathUtils.GetPath(BasePathType.StreamingAssets, uri);

                    var obj = await _fileLoader.Load(absolutePath, type, context, token);
                    if (obj == null) return ResourceId.Null;

                    var resourceId = _registry.Add(uri, uriType, type, obj);
                    BHLogger.Log<ResourceManager>(
                        $"Load resourceId: {resourceId}, type: {type}, uriType: {uriType}, uri: {uri}");
                    return resourceId;
                }
                // An unknown uri type is a MISSING RESOURCE (reachable from authored data), not an exception.
                default:
                {
                    BHLogger.LogWarning<ResourceManager>(
                        $"Can't load resource with unknown uri type {(byte)uriType}, uri={uri}");
                    return ResourceId.Null;
                }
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
                // Nothing was ever loaded under this type, so there is no loader to release it
                // from - but DestroyResource below still runs, so an engine object is not stranded.
                default:
                {
                    BHLogger.LogWarning<ResourceManager>($"Can't unload resource {resourceId} " +
                        $"with unknown uri type {(byte)descriptor.UriType}");
                    break;
                }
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