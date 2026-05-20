using System;
using System.IO;
using System.Threading;
using BH.Shared.Logging;
using BHSDK.Models.Enum.Resources;
using Core.Services.Registries;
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

        public async UniTask<object> Load(string uri, ResourceType type, CancellationToken token)
        {
            switch (type)
            {
                case ResourceType.Bytes:
                {
                    return WebRequestUtils.LoadBytes(uri, _defaultTimeout);
                }
                case ResourceType.Text:
                {
                    return WebRequestUtils.LoadText(uri, _defaultTimeout);
                }
                case ResourceType.Texture:
                {
                    var textureBytes = await WebRequestUtils.LoadBytes(uri, _defaultTimeout);
                    if (textureBytes == null) return null;
                    
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                    };
                    if (!texture.LoadImage(textureBytes))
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
                    
                    var fontBytes = await WebRequestUtils.LoadBytes(uri, _defaultTimeout);
                    if (fontBytes == null) return null;

                    var fontAsset = UniTextFont.CreateFontAsset(fontBytes);
                    if (!fontAsset)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Failed to create font asset from url {uri}");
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