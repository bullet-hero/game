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
        // The timeout is the PLAYER's (UserSettings.General.ResourceWebTimeout), held as the live
        // group rather than as a captured number so a change reaches the next request with nothing
        // to push - the same arrangement TexturesGraphicsSettings already has. It used to come off
        // ResourceSettings, a project asset, while the settings screen wrote the player's copy and
        // nothing ever read it (docs/issues/EDITOR_SETTINGS_HISTORY.md).
        //
        // Seconds, and UnityWebRequest.timeout is an int, so the float is rounded at this one
        // boundary; a value below one second would mean "no timeout" to UnityWebRequest, which is
        // the opposite of what asking for a short one means, hence the floor of 1.

        private readonly GeneralSettings _settings;

        private int Timeout => Mathf.Max(1, Mathf.RoundToInt(_settings.ResourceWebTimeout));

        public WebResourceLoader(GeneralSettings settings)
        {
            _settings = settings;
        }
        public void Dispose()
        {
            
        }

        public async UniTask<object> Load(string uri, ResourceType type, ResourceContext context, CancellationToken token)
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
                    // Fetched as bytes rather than through UnityWebRequestTexture, unlike every
                    // other resource kind here: DownloadHandlerTexture decodes the image itself and
                    // hands back a finished readable RGBA32 texture, which is exactly the decision
                    // TextureLoadPlan exists to make. One decoder for both loaders is also what
                    // stops a level from looking different depending on where its image came from.
                    var textureBytes = await WebRequestUtils.LoadBytes(uri, Timeout, token);
                    if (textureBytes == null) return null;

                    var plan = TextureLoadPlanner.Resolve(context.TextureKind, context.TextureSettings,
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
                    
                    using var request = ResourceUtils.CreateAudioClipRequest(uri, audioType);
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
        public void Unload(ResourceDescriptor descriptor) { }

        private async UniTask<AudioType> GetAudioType(string uri, CancellationToken token)
        {
            // 1. Get with mime type from HEAD
            using var headRequest = UnityWebRequest.Head(uri);
            await headRequest.SendWebRequest().ToUniTask(cancellationToken: token);

            if (headRequest.result == UnityWebRequest.Result.Success)
            {
                var contentType = headRequest.GetResponseHeader("Content-Type"); 
                var audioType = ResourceUtils.GetAudioTypeFromMimeType(contentType);
                if (audioType != AudioType.UNKNOWN) return audioType;
            }
            
            // 2. Get with file extension
            var extension = Path.GetExtension(uri);
            if (!string.IsNullOrEmpty(extension))
            {
                var audioType = ResourceUtils.GetAudioTypeFromFileExtension(extension);
                if (audioType != AudioType.UNKNOWN) return audioType;
            }
            return AudioType.UNKNOWN;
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