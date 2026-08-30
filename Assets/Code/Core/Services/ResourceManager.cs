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

                    // The base is already resolved, so persistentDataPath is NOT prefixed here any
                    // more - and that is the whole point rather than a tidy-up. Prefixing it onto
                    // an absolute base is dropped by Path.Combine (rooted), while prefixing it onto
                    // a jar: base is not, which produced "/data/.../jar:file:///..." on Android and
                    // nowhere else. CombineUri is what serves both shapes, and it refuses a rooted
                    // uri rather than letting it walk out of the level.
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
                    // The context's base is NOT mixed in here. Since it became a resolved location
                    // it can already BE a StreamingAssets uri (that is how a builtin level resolves
                    // its own files, through LevelPath above), so folding it in again would compose
                    // the same root twice. A StreamingAssets uri is relative to StreamingAssets, and
                    // to nothing else.
                    var absolutePath = PathUtils.GetPath(BasePathType.StreamingAssets, uri);

                    var obj = await _fileLoader.Load(absolutePath, type, context, token);
                    if (obj == null) return ResourceId.Null;

                    var resourceId = _registry.Add(uri, uriType, type, obj);
                    BHLogger.Log<ResourceManager>(
                        $"Load resourceId: {resourceId}, type: {type}, uriType: {uriType}, uri: {uri}");
                    return resourceId;
                }
                // A level carrying a uri type this build does not know is a MISSING RESOURCE, not
                // an exception thrown across a loading screen - the stance LevelLoaderService and
                // KeyBindingMask already take, degrade toward the default rather than toward a
                // crash. It is reachable from authored data alone, since ResourceKey.UriType is
                // checked by a rule that reports rather than refuses.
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