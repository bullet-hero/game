using System;
using System.IO;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services.Registries;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Resources;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using BH.SDK.Models.SettingGroups;
using LightSide;
using UnityEngine;
using UnityEngine.Networking;

namespace BH.Core.Services.Loaders
{
    public class WebResourceLoader : IResourceLoader, IDisposable
    {
        // Player's timeout (UserSettings.General.ResourceWebTimeout), live; rounded to int seconds, floor 1
        // (0 means "no timeout" to UnityWebRequest). Why: Docs/Architecture/RESOURCES.md

        private readonly GeneralSettings _settings;

        private int Timeout => Mathf.Max(1, Mathf.RoundToInt(_settings.ResourceWebTimeout));

        public WebResourceLoader(GeneralSettings settings)
        {
            _settings = settings;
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
                    return await WebRequestUtils.LoadBytes(uri, Timeout, token);
                }
                case ResourceType.Text:
                {
                    return await WebRequestUtils.LoadText(uri, Timeout, token);
                }
                case ResourceType.Texture:
                {
                    // Bytes, not UnityWebRequestTexture: one decoder (TextureLoadPlan) for both loaders.
                    var textureBytes = await WebRequestUtils.LoadBytes(uri, Timeout, token);
                    if (textureBytes == null) return null;

                    var plan = TextureLoadPlanner.Resolve(context.Texture, context.TextureSettings,
                        ImageHeaderReader.Read(textureBytes));

                    var texture = TextureDecoder.Decode(textureBytes, plan, uri);
                    if (texture == null)
                    {
                        BHLogger.LogWarning<WebResourceLoader>($"Can't parse downloaded data to texture {uri}");
                        return null;
                    }

                    return texture;
                }
                case ResourceType.Audio:
                {
                    var audioType = await GetAudioType(uri, token);
                    if (audioType == AudioType.UNKNOWN)
                    {
                        BHLogger.LogWarning<WebResourceLoader>($"Cannot load audio by uri {uri}");
                        return null;
                    }

                    using var request = ResourceUtils.CreateAudioClipRequest(uri, audioType, context.Audio);
                    request.timeout = Timeout;
                    try
                    {
                        await request.SendWebRequest().ToUniTask(cancellationToken: token);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception e)
                    {
                        BHLogger.LogWarning<WebResourceLoader>($"Couldn't load data as audio: {e}");
                        return null;
                    }

                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        BHLogger.LogWarning<WebResourceLoader>($"Can't load resource by url {uri} ({request.result})");
                        return null;
                    }

                    return DownloadHandlerAudioClip.GetContent(request);
                }
                case ResourceType.Font:
                {
                    var fontType = GetFontType(uri);
                    if (fontType == FontResourceType.Undefined)
                    {
                        BHLogger.LogWarning<WebResourceLoader>($"Cannot load font by uri {uri}");
                        return null;
                    }

                    var fontBytes = await WebRequestUtils.LoadBytes(uri, Timeout, token);
                    if (fontBytes == null) return null;

                    var fontAsset = UniTextFont.CreateFontAsset(fontBytes);
                    if (!fontAsset)
                    {
                        BHLogger.LogWarning<WebResourceLoader>($"Failed to create font asset from url {uri}");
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

        // The extension answers first; HEAD is only the fallback for a uri with no extension.

        /// <summary> Resolves an audio URI's format, preferring its extension over a HEAD request.
        /// </summary>
        private async UniTask<AudioType> GetAudioType(string uri, CancellationToken token)
        {
            // 1. Get with file extension - free, and right nearly every time
            var extension = Path.GetExtension(uri);
            if (!string.IsNullOrEmpty(extension))
            {
                var byExtension = ResourceUtils.GetAudioTypeFromFileExtension(extension);
                if (byExtension != AudioType.UNKNOWN) return byExtension;
            }

            // 2. Get with mime type from HEAD - one extra round trip, for a URI that named nothing
            using var headRequest = UnityWebRequest.Head(uri);
            headRequest.timeout = Timeout;
            await headRequest.SendWebRequest().ToUniTask(cancellationToken: token);

            if (headRequest.result != UnityWebRequest.Result.Success) return AudioType.UNKNOWN;

            var contentType = headRequest.GetResponseHeader("Content-Type");
            return ResourceUtils.GetAudioTypeFromMimeType(contentType);
        }

        private FontResourceType GetFontType(string uri)
        {
            // 1. Get with file extension
            var extension = Path.GetExtension(uri);
            if (!string.IsNullOrEmpty(extension))
            {
                var fontType = ResourceUtils.GetFontTypeFromFileExtension(extension);
                if (fontType != FontResourceType.Undefined) return fontType;
            }

            return FontResourceType.Undefined;
        }
    }
}