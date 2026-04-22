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
                    try
                    {
                        return await File.ReadAllBytesAsync(uri).AsUniTask();
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"Couldn't read file as bytes: {e}");
                        return null;
                    }
                }
                case ResourceType.Text:
                {
                    try
                    {
                        return await File.ReadAllTextAsync(uri).AsUniTask();
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"Couldn't read file as text: {e}");
                        return null;
                    }
                }
                case ResourceType.Texture:
                {
                    byte[] textureData;
                    try
                    {
                        textureData = await File.ReadAllBytesAsync(uri).AsUniTask();
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"Couldn't read file as texture: {e}");
                        return null;
                    }
                    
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
                    try
                    {
                        await request.SendWebRequest().ToUniTask();
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"Couldn't read file as audio: {e}");
                        return null;
                    }
                    
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning($"Can't load audio by uri {audioUri}");
                        return null;
                    }
                    
                    return DownloadHandlerAudioClip.GetContent(request);
                }
                case ResourceType.Font:
                {
                    var fontType = ResourceStatic.GetFontTypeFromFileExtension(fileInfo.Extension);
                    if (fontType == FontResourceType.Undefined)
                    {
                        Debug.LogWarning($"Can't load font with extension {fileInfo.Extension}");
                        return null;
                    }
                    
                    byte[] fontBytes;
                    try
                    {
                        fontBytes = await File.ReadAllBytesAsync(fileInfo.FullName).AsUniTask();
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"Couldn't read file as font: {e}");
                        return null;
                    }
                    
                    var fontAsset = UniTextFont.CreateFontAsset(fontBytes);
                    if (!fontAsset)
                    {
                        Debug.LogWarning($"Failed to create font asset from {fileInfo.Name}");
                        return null;
                    }
                    return fontAsset;
                }
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public void Unload(ResourceDescriptor descriptor) { }
    }
}