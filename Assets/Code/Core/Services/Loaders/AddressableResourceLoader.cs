using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Services.Registries;
using BH.SDK.Models.Enums.Resources;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using LightSide;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace BH.Core.Services.Loaders
{
    public class AddressableResourceLoader : IResourceLoader, IDisposable
    {
        private readonly Dictionary<string, AsyncOperationHandle> _handles;

        public AddressableResourceLoader(int initialCapacity = 16)
        {
            _handles = new Dictionary<string, AsyncOperationHandle>(initialCapacity);
        }
        public void Dispose()
        {
            foreach (var handle in _handles.Values)
                handle.Release();
            _handles.Clear();
        }
        
        public async UniTask<object> Load(string uri, ResourceType type, CancellationToken token)
        {
            switch (type)
            {
                case ResourceType.Bytes:
                {
                    IBytesDataProvider data;
                    try
                    {
                        var handle = Addressables.LoadAssetAsync<IBytesDataProvider>(uri);
                        data = await handle.ToUniTask();
                        _handles.Add(uri, handle);
                    }
                    catch (Exception e)
                    {
                        BHLogger.LogWarning<AddressableResourceLoader>($"Couldn't load addressable as bytes: {e}");
                        return null;
                    }
                    return data.Data;
                }
                case ResourceType.Text:
                {
                    ITextDataProvider data;
                    try
                    {
                        var handle = Addressables.LoadAssetAsync<ITextDataProvider>(uri);
                        data = await handle.ToUniTask();
                        _handles.Add(uri, handle);
                    }
                    catch (Exception e)
                    {
                        BHLogger.LogWarning<AddressableResourceLoader>($"Couldn't load addressable as text: {e}");
                        return null;
                    }
                    return data.Text;
                }
                case ResourceType.Texture:
                {
                    Texture2D data;
                    try
                    {
                        var handle = Addressables.LoadAssetAsync<Texture2D>(uri);
                        data = await handle.ToUniTask();
                        _handles.Add(uri, handle);
                    }
                    catch (Exception e)
                    {
                        BHLogger.LogWarning<AddressableResourceLoader>($"Couldn't load addressable as texture: {e}");
                        return null;
                    }
                    return data;
                }
                case ResourceType.Audio:
                {
                    AudioClip data;
                    try
                    {
                        var handle = Addressables.LoadAssetAsync<AudioClip>(uri);
                        data = await handle.ToUniTask();
                        _handles.Add(uri, handle);
                    }
                    catch (Exception e)
                    {
                        BHLogger.LogWarning<AddressableResourceLoader>($"Couldn't load addressable as audio: {e}");
                        return null;
                    }
                    return data;
                }
                case ResourceType.Font:
                {
                    UniTextFont data;
                    try
                    {
                        var handle = Addressables.LoadAssetAsync<UniTextFont>(uri);
                        data = await handle.ToUniTask();
                        _handles.Add(uri, handle);
                    }
                    catch (Exception e)
                    {
                        BHLogger.LogWarning<AddressableResourceLoader>($"Couldn't load addressable as font: {e}");
                        return null;
                    }
                    return data;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public void Unload(ResourceDescriptor descriptor)
        {
            if (_handles.Remove(descriptor.Uri, out var handle))
                Addressables.Release(handle);
        }
    }
}