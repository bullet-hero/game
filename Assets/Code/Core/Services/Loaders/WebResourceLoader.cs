using System;
using System.IO;
using BHSDK.Models.Enum.Resources;
using Core.Utils;
using Cysharp.Threading.Tasks;
using LightSide;
using UnityEngine;
using UnityEngine.Networking;
using Object = UnityEngine.Object;

namespace Core.Services.Loaders
{
    public class WebResourceLoader : IResourceLoader, IDisposable
    {
        public WebResourceLoader()
        {
            // TODO add caching in another service
        }
        public void Dispose()
        {
            
        }

        public async UniTask<object> Load(string uri, ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Bytes:
                {
                    using var request = UnityWebRequest.Get(uri);
                    await request.SendWebRequest().ToUniTask();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning($"Can't load resource by url {uri} ({request.result})");
                        return null;
                    }
                    return request.downloadHandler.data;
                }
                case ResourceType.Text:
                {
                    using var request = UnityWebRequest.Get(uri);
                    await request.SendWebRequest().ToUniTask();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning($"Can't load resource by url {uri} ({request.result})");
                        return null;
                    }
                    return request.downloadHandler.text;
                }
                case ResourceType.Texture:
                {
                    using var request = UnityWebRequestTexture.GetTexture(uri);
                    await request.SendWebRequest().ToUniTask();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning($"Can't load resource by url {uri} ({request.result})");
                        return null;
                    }
                    return DownloadHandlerTexture.GetContent(request);
                }
                case ResourceType.Audio:
                {
                    var audioType = await GetAudioType(uri);
                    if (audioType == AudioType.UNKNOWN)
                    {
                        Debug.LogWarning($"Cannot load audio by uri {uri}");
                        return null;
                    }
                    
                    using var request = UnityWebRequestMultimedia.GetAudioClip(uri, audioType);
                    await request.SendWebRequest().ToUniTask();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning($"Can't load resource by url {uri} ({request.result})");
                        return null;
                    }
                    return DownloadHandlerAudioClip.GetContent(request);
                }
                case ResourceType.Font:
                {
                    var fontType = GetFontType(uri);
                    if (fontType == FontResourceType.Undefined)
                    {
                        Debug.LogWarning($"Cannot load font by uri {uri}");
                        return null;
                    }
                    
                    using var request = UnityWebRequest.Get(uri);
                    await request.SendWebRequest().ToUniTask();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning($"Can't load resource by url {uri} ({request.result})");
                        return null;
                    }
                    
                    var fontAsset = UniTextFont.CreateFontAsset(request.downloadHandler.data);
                    if (!fontAsset)
                    {
                        Debug.LogWarning($"Failed to create font asset from url {uri}");
                        return null;
                    }

                    var fontsAsset = ScriptableObject.CreateInstance<UniTextFontStack>();
                    fontsAsset.families = new[] { new FontFamily { primary = fontAsset } };
                    
                    return fontsAsset;
                }
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public void Unload(ResourceDescriptor descriptor)
        {
            ResourceStatic.DestroyResource(descriptor);
        }

        private async UniTask<AudioType> GetAudioType(string uri)
        {
            // 1. Get with mime type from HEAD
            using var headRequest = UnityWebRequest.Head(uri);
            await headRequest.SendWebRequest().ToUniTask();

            if (headRequest.result == UnityWebRequest.Result.Success)
            {
                var contentType = headRequest.GetResponseHeader("Content-Type"); 
                var audioType = ResourceStatic.GetAudioTypeFromMimeType(contentType);
                if (audioType != AudioType.UNKNOWN) return audioType;
            }
            
            // 2. Get with file extension
            var extension = Path.GetExtension(new Uri(uri).AbsolutePath);
            if (string.IsNullOrEmpty(extension))
            {
                var audioType = ResourceStatic.GetAudioTypeFromFileExtension(extension);
                if (audioType != AudioType.UNKNOWN) return audioType;
            }
            return AudioType.UNKNOWN;
        }
        private FontResourceType GetFontType(string uri)
        {
            // 1. Get with file extension
            var extension = Path.GetExtension(new Uri(uri).AbsolutePath);
            if (string.IsNullOrEmpty(extension))
            {
                var fontType = ResourceStatic.GetFontTypeFromFileExtension(extension);
                if (fontType != FontResourceType.Undefined) return fontType;
            }
            return FontResourceType.Undefined;
        }
    }
}