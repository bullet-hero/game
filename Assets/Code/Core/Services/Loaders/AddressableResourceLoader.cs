using System;
using System.Collections.Generic;
using BHSDK.Models.Base;
using BHSDK.Models.Enum.Resources;
using Core.Utils;
using Cysharp.Threading.Tasks;
using LightSide;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using Object = UnityEngine.Object;

namespace Core.Services.Loaders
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
        
        public async UniTask<object> Load(string uri, ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Bytes:
                {
                    var handle = Addressables.LoadAssetAsync<byte[]>(uri);
                    _handles.Add(uri, handle);
                    return await handle;
                }
                case ResourceType.Text:
                {
                    var handle = Addressables.LoadAssetAsync<string>(uri);
                    _handles.Add(uri, handle);
                    return await handle;
                }
                case ResourceType.Texture:
                {
                    var handle = Addressables.LoadAssetAsync<Texture2D>(uri);
                    _handles.Add(uri, handle);
                    return await handle;
                }
                case ResourceType.Audio:
                {
                    var handle = Addressables.LoadAssetAsync<AudioClip>(uri);
                    _handles.Add(uri, handle);
                    return await handle;
                }
                case ResourceType.Font:
                {
                    var handle = Addressables.LoadAssetAsync<UniTextFontStack>(uri);
                    _handles.Add(uri, handle);
                    return await handle;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public void Unload(ResourceDescriptor descriptor)
        {
            ResourceStatic.DestroyResource(descriptor);
            if (_handles.Remove(descriptor.Uri, out var handle))
                Addressables.Release(handle);
        }
    }
}