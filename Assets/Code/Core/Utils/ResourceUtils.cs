using System.IO;
using BH.Core.Models;
using BH.Core.Services.Registries;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.SettingGroups.Graphics;
using BH.Shared.Logging;
using LightSide;
using UnityEngine;
using UnityEngine.Networking;
using Object = UnityEngine.Object;

namespace BH.Core.Utils
{
    public static class ResourceUtils
    {
        public const string FilePathPrefix = "file://";

        // UnityWebRequest needs a real scheme for a local file. Windows tolerates a bare drive path,
        // Android does not - a bare "/storage/..." fails the request outright, which is what made
        // every level-local audio file load on PC and silently fail on phones. Every filesystem read
        // in this project goes through here rather than concatenating the prefix at the call site,
        // since the paths that already carry a scheme (Android's StreamingAssets is a jar: URI) must
        // pass through untouched - prefixing one produces "file://jar:file://..." and fails too.
        public static string ToFileUri(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            return path.Contains("://") ? path : FilePathPrefix + path;
        }

        // A level lives at a BASE LOCATION, and on Android that base is a jar: URI rather than a
        // path - so joining a resource onto it cannot go through Path.Combine. Three separate
        // reasons, and only the first is about separators:
        //
        // - Path.Combine DISCARDS its left argument when the right one is rooted, so an authored
        //   uri of "/music.mp3" silently resolves outside the level folder. Refused here.
        // - On Windows it joins with a backslash, which is not legal in a URI path, and ToFileUri
        //   passes a string that already carries a scheme through untouched - so the backslash
        //   would reach UnityWebRequest verbatim.
        // - It cannot be preceded by PathUtils.GetPath either: prefixing persistentDataPath onto
        //   an absolute base is dropped (rooted), while prefixing it onto a jar: base is NOT, and
        //   the result is "/data/.../jar:file:///...". That asymmetry fails on Android alone.
        //
        // A refusal returns null, which every caller already treats as a missing resource.

        /// <summary> Joins a resource uri onto a level base that may be a path or a URI. </summary>
        public static string CombineUri(string basePath, string relative)
        {
            if (string.IsNullOrEmpty(basePath) || string.IsNullOrEmpty(relative))
            {
                BHLogger.LogWarning($"Can't combine uri, base='{basePath}' relative='{relative}'",
                    null, nameof(ResourceUtils));
                return null;
            }

            if (relative[0] == '/' || relative[0] == '\\' || Path.IsPathRooted(relative))
            {
                BHLogger.LogWarning($"Can't combine rooted uri '{relative}', it would leave the level",
                    null, nameof(ResourceUtils));
                return null;
            }

            if (!basePath.Contains("://")) return Path.Combine(basePath, relative);

            var tail = relative.Replace('\\', '/');
            while (tail.Contains("//")) tail = tail.Replace("//", "/");
            return basePath.TrimEnd('/') + "/" + tail;
        }

        // The settings are passed as the LIVE object off UserSettings rather than as a copy: a
        // context outlives the moment it was built (one is held for as long as a level is open), and
        // a copy would pin whatever the player had chosen when the level was opened.

        /// <summary> The canonical one: a level's resolved base, whatever produced it. </summary>
        public static ResourceContext CreateContext(string levelBase,
            TexturesGraphicsSettings textureSettings = null)
        {
            return new ResourceContext(levelBase, textureSettings);
        }

        public static ResourceContext CreateContext(LevelMetaInfo metaInfo,
            TexturesGraphicsSettings textureSettings = null)
        {
            return new ResourceContext(metaInfo.BaseLocation, textureSettings);
        }
        public static ResourceContext CreateContext(DirectoryInfo levelDirectory,
            TexturesGraphicsSettings textureSettings = null)
        {
            return new ResourceContext(levelDirectory?.FullName, textureSettings);
        }
        
        // Every audio request in the project is built here rather than at the two call sites, because
        // the load type is not a per-loader detail - it decides what a level costs to open and what
        // it costs to hold, and the two loaders must not be able to disagree about it.
        //
        // DownloadHandlerAudioClip defaults to DecompressOnLoad: the whole file is decoded to PCM on
        // the MAIN thread the moment the request completes (it shows up as SoundManager.LoadFMODSound -
        // Unity's own audio backend, nothing to do with the FMOD Studio integration), and the PCM then
        // sits in memory. An 8.6 MB Vorbis track measured ~316 ms of that spike and roughly 90 MB
        // resident. CompressedInMemory keeps the compressed bytes instead and lets the audio thread
        // decode as it plays: no spike, an order of magnitude less memory - which matters most on the
        // mobile targets - and the cost moves to seeking, which re-decodes from the nearest packet.
        // Streaming would be cheaper again on memory and is deliberately NOT used: a streamed clip
        // cannot be played by two sources at once, and seeking it is the most expensive of the three,
        // which is the wrong trade for an editor whose timeline is scrubbed by hand.

        /// <summary> Builds a request whose AudioClip stays compressed in memory. </summary>
        public static UnityWebRequest CreateAudioClipRequest(string uri, AudioType audioType)
        {
            var request = UnityWebRequestMultimedia.GetAudioClip(uri, audioType);
            if (request.downloadHandler is DownloadHandlerAudioClip handler)
                handler.compressed = true;
            return request;
        }

        public static AudioType GetAudioTypeFromFileExtension(string extension)
        {
            return extension?.ToLower() switch
            {
                // Core formats
                ".mp3" or ".mp2" => AudioType.MPEG,
                ".wav" or ".wave" => AudioType.WAV,
                ".ogg" or ".oga" => AudioType.OGGVORBIS,
        
                // AIFF formats (both extension variants)
                ".aiff" or ".aif" => AudioType.AIFF,
        
                // FLAC (unsupported by Unity)
                ".flac" => AudioType.UNKNOWN,
        
                // Tracker modules
                ".mod" => AudioType.MOD, // Protracker / Fasttracker MOD
                ".xm" => AudioType.XM, // FastTracker 2 XM
                ".it" => AudioType.IT, // Impulse Tracker IT
                ".s3m" => AudioType.S3M, // ScreamTracker 3 S3M
        
                // Platform-dependent extensions
                ".vag" => AudioType.VAG, // PlayStation VAG
                ".xma" => AudioType.XMA, // Xbox 360 XMA
        
                // AAC — not for all platforms
                ".aac" or ".m4a" or ".mp4" => AudioType.ACC,
        
                // Остальное — неизвестно
                _ => AudioType.UNKNOWN
            };
        }
        
        public static AudioType GetAudioTypeFromMimeType(string mimeType)
        {
            return mimeType?.ToLower() switch
            {
                "application/mpeg" or "audio/mpeg" => AudioType.MPEG,     // MP3
                "application/mp3" or "audio/mp3" => AudioType.MPEG,
                "application/ogg" or "audio/ogg" => AudioType.OGGVORBIS,  // OGG
                "application/wav" or "audio/wav" => AudioType.WAV,        // WAV
                "application/x-wav" or "audio/x-wav" => AudioType.WAV,
                "application/aac" or "audio/aac" => AudioType.ACC,        // AAC
                "application/mp4" or "audio/mp4" => AudioType.MPEG,       // MP4/M4A
                "application/x-m4a" or "audio/x-m4a" => AudioType.MPEG,
                "application/flac" or "audio/flac" => AudioType.UNKNOWN,  // FLAC not supported natively
                _ => AudioType.UNKNOWN
            };
        }

        public static FontResourceType GetFontTypeFromFileExtension(string extension)
        {
            return extension?.ToLower() switch
            {
                ".ttf" => FontResourceType.TTF,
                ".otf" => FontResourceType.OTF,
                ".ttc" => FontResourceType.TTC,
                _ => FontResourceType.Undefined,
            };
        }

        public static void DestroyResource(ResourceDescriptor descriptor)
        {
            switch (descriptor.Type)
            {
                case ResourceType.Bytes:
                case ResourceType.Text:
                {
                    break;
                }
                case ResourceType.Texture:
                {
                    if (descriptor.Object is Texture2D texture)
                        Object.Destroy(texture);
                    break;
                }
                case ResourceType.Audio:
                {
                    if (descriptor.Object is AudioClip clip)
                        Object.Destroy(clip);
                    break;
                }
                case ResourceType.Font:
                {
                    if (descriptor.Object is UniTextFont font)
                        Object.Destroy(font);
                    break;
                }
                // ResourceType, NOT ResourceUriType - a different enum and therefore a separate
                // decision from ResourceManager's two. Nothing authored reaches here, since the
                // type is chosen by the caller rather than read out of a level; an unknown value is
                // a bug in this project. It still must not throw, because this runs during teardown
                // and an exception would strand every resource after it.
                default:
                {
                    BHLogger.LogWarning($"Can't destroy resource with unknown type {(byte)descriptor.Type}",
                        null, nameof(ResourceUtils));
                    break;
                }
            }
        }
    }
}