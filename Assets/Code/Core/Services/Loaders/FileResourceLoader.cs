using System;
using System.IO;
using BH.Shared.Logging;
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
        private readonly int _defaultTimeout;

        public FileResourceLoader(int defaultTimeout = 10)
        {
            _defaultTimeout = defaultTimeout;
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
                    request.timeout = _defaultTimeout;
                    try
                    {
                        await request.SendWebRequest().ToUniTask();
                    }
                    catch (Exception e)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Couldn't load data as bytes: {e}");
                        return null;
                    }

                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Can't load resource by url {uri} ({request.result})");
                        return null;
                    }

                    return request.downloadHandler.data;
                }
                case ResourceType.Text:
                {
                    using var request = UnityWebRequest.Get(uri);
                    request.timeout = _defaultTimeout;
                    try
                    {
                        await request.SendWebRequest().ToUniTask();
                    }
                    catch (Exception e)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Couldn't load data as text: {e}");
                        return null;
                    }
                    
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Can't load resource by url {uri} ({request.result})");
                        return null;
                    }
                    return request.downloadHandler.text;
                }
                case ResourceType.Texture:
                {
                    using var request = UnityWebRequest.Get(uri);
                    request.timeout = _defaultTimeout;
                    try
                    {
                        await request.SendWebRequest().ToUniTask();
                    }
                    catch (Exception e)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Couldn't load data as texture: {e}");
                        return null;
                    }

                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Can't load resource by url {uri} ({request.result})");
                        return null;
                    }
                    var textureData = request.downloadHandler.data;
                    
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                    };
                    if (!texture.LoadImage(textureData))
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Can't parse file to texture {uri}");
                        return null;
                    }

                    return texture;
                }
                case ResourceType.Audio:
                {
                    var extension = Path.GetExtension(uri);
                    var audioType = ResourceStatic.GetAudioTypeFromFileExtension(extension);
                    if (audioType == AudioType.UNKNOWN)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Cannot load audio with extension {extension}");
                        return null;
                    }
                    
                    try
                    {
                        using var request = UnityWebRequestMultimedia.GetAudioClip(uri, audioType);
                        request.timeout = _defaultTimeout;
                        await request.SendWebRequest().ToUniTask();
                        
                        if (request.result != UnityWebRequest.Result.Success)
                        {
                            BHLogger.LogWarning<FileResourceLoader>($"Can't load audio by uri {uri}");
                            return null;
                        }
                        return DownloadHandlerAudioClip.GetContent(request);
                    }
                    catch (Exception e)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Couldn't read file as audio, uri: {uri}, exception: {e}");
                        return null;
                    }
                }
                case ResourceType.Font:
                {
                    var extension = Path.GetExtension(uri);
                    var fontType = ResourceStatic.GetFontTypeFromFileExtension(extension);
                    if (fontType == FontResourceType.Undefined)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Can't load font with extension {extension}");
                        return null;
                    }
                    
                    using var request = UnityWebRequest.Get(uri);
                    request.timeout = _defaultTimeout;
                    try
                    {
                        await request.SendWebRequest().ToUniTask();
                    }
                    catch (Exception e)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Couldn't load data as font: {e}");
                        return null;
                    }

                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Can't load resource by url {uri} ({request.result})");
                        return null;
                    }
                    var fontBytes = request.downloadHandler.data;

                    var fontAsset = UniTextFont.CreateFontAsset(fontBytes);
                    if (!fontAsset)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Failed to create font asset from url {uri} ({request.result})");
                        return null;
                    }

                    return fontAsset;
                }
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public void Unload(ResourceDescriptor descriptor)
        {
        }
    }
}