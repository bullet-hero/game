using System;
using System.IO;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services.Registries;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Resources;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using LightSide;
using UnityEngine;
using UnityEngine.Networking;

namespace BH.Core.Services.Loaders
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

        public async UniTask<object> Load(string uri, ResourceType type, ResourceContext context,
            CancellationToken token)
        {
            switch (type)
            {
                case ResourceType.Bytes:
                {
                    return await WebRequestUtils.LoadBytes(uri, _defaultTimeout, token);
                }
                case ResourceType.Text:
                {
                    return await WebRequestUtils.LoadText(uri, _defaultTimeout, token);
                }
                case ResourceType.Texture:
                {
                    var textureBytes = await WebRequestUtils.LoadBytes(uri, _defaultTimeout, token);
                    if (textureBytes == null) return null;

                    var plan = TextureLoadPlanner.Resolve(context.TextureKind, context.TextureSettings,
                        ImageHeaderReader.Read(textureBytes));

                    var texture = TextureDecoder.Decode(textureBytes, plan, uri);
                    if (texture == null)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Can't parse file to texture {uri}");
                        return null;
                    }

                    return texture;
                }
                case ResourceType.Audio:
                {
                    var extension = Path.GetExtension(uri);
                    var audioType = ResourceUtils.GetAudioTypeFromFileExtension(extension);
                    if (audioType == AudioType.UNKNOWN)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Cannot load audio with extension {extension}");
                        return null;
                    }

                    try
                    {
                        using var request =
                            ResourceUtils.CreateAudioClipRequest(ResourceUtils.ToFileUri(uri), audioType);
                        request.timeout = _defaultTimeout;
                        await request.SendWebRequest().ToUniTask(cancellationToken: token);

                        if (request.result != UnityWebRequest.Result.Success)
                        {
                            BHLogger.LogWarning<FileResourceLoader>($"Can't load audio by uri {uri}");
                            return null;
                        }

                        return DownloadHandlerAudioClip.GetContent(request);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception e)
                    {
                        BHLogger.LogWarning<FileResourceLoader>(
                            $"Couldn't read file as audio, uri: {uri}, exception: {e}");
                        return null;
                    }
                }
                case ResourceType.Font:
                {
                    var extension = Path.GetExtension(uri);
                    var fontType = ResourceUtils.GetFontTypeFromFileExtension(extension);
                    if (fontType == FontResourceType.Undefined)
                    {
                        BHLogger.LogWarning<FileResourceLoader>($"Can't load font with extension {extension}");
                        return null;
                    }

                    var fontBytes = await WebRequestUtils.LoadBytes(uri, _defaultTimeout, token);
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