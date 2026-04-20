using System;
using System.IO;
using BHSDK.Models.Base;
using BHSDK.Models.Enum.Resources;
using Core.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Core.Services.Loaders
{
    public class FileResourceLoader : IResourceLoader, IDisposable
    {
        public void Dispose()
        {
            
        }

        public async UniTask<object> Load(string uri, ResourceType type)
        {
            var fileInfo = new FileInfo(uri);
            if (!fileInfo.Exists)
            {
                Debug.LogWarning($"File {uri} does not exist");
                return null;
            }
            
            switch (type)
            {
                case ResourceType.Bytes:
                {
                    return await File.ReadAllBytesAsync(uri).AsUniTask();
                }
                case ResourceType.Text:
                {
                    return await File.ReadAllTextAsync(uri).AsUniTask();
                }
                case ResourceType.Texture:
                {
                    var textureData = await File.ReadAllBytesAsync(uri).AsUniTask();
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                    };
                    if (!texture.LoadImage(textureData))
                    {
                        Debug.LogWarning($"Can't parse file to texture {uri}");
                        return null;
                    }
                    return texture;
                }
                case ResourceType.Audio:
                {
                    var audioType = ResourceStatic.GetAudioTypeFromFileExtension(fileInfo.Extension);
                    if (audioType == AudioType.UNKNOWN)
                    {
                        Debug.LogWarning($"Cannot load audio with extension {fileInfo.Extension}");
                        return null;
                    }
                    var audioUri = ResourceStatic.FilePathToUri(uri);
                    
                    var request = UnityWebRequestMultimedia.GetAudioClip(audioUri, audioType);
                    await request.SendWebRequest().ToUniTask();
                    
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning($"Can't load audio by uri {audioUri}");
                        return null;
                    }
                    
                    return DownloadHandlerAudioClip.GetContent(request);
                }
                case ResourceType.Font:
                {
                    return null;
                }
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public void Unload(string uri, ResourceType type)
        {
            
        }
    }
}