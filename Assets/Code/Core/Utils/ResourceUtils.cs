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

        // A real scheme is needed for a local file (a bare "/storage/..." fails on Android). Every filesystem
        // read goes through here; a path that already has a scheme (a jar: URI) passes untouched, else
        // "file://jar:file://".
        public static string ToFileUri(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            return path.Contains("://") ? path : FilePathPrefix + path;
        }

        // Not Path.Combine: it DISCARDS the left side for a rooted right one, joins with a backslash on
        // Windows and cannot follow PathUtils.GetPath on a jar: base. A refusal returns null (a missing
        // resource). Reasons in full: Docs/Architecture/RESOURCES.md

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
            TexturesGraphicsSettings textureSettings = null,
            AudioLoadMode audio = AudioLoadMode.DecompressOnLoad)
        {
            return new ResourceContext(levelBase, textureSettings, audio);
        }

        public static ResourceContext CreateContext(LevelMetaInfo metaInfo,
            TexturesGraphicsSettings textureSettings = null,
            AudioLoadMode audio = AudioLoadMode.DecompressOnLoad)
        {
            return new ResourceContext(metaInfo.BaseLocation, textureSettings, audio);
        }
        public static ResourceContext CreateContext(DirectoryInfo levelDirectory,
            TexturesGraphicsSettings textureSettings = null,
            AudioLoadMode audio = AudioLoadMode.DecompressOnLoad)
        {
            return new ResourceContext(levelDirectory?.FullName, textureSettings, audio);
        }
        
        // Every audio request is built here; WHICH mode is AudioLoadPlanner's answer. The default decodes the
        // whole file to PCM on the MAIN thread; CompressedInMemory moves the cost to reading and seeking (the
        // editor). Streaming is deliberately not used. Numbers and the reason: Docs/Architecture/RESOURCES.md

        /// <summary> Builds an audio request under the mode the caller's context resolved to. </summary>
        public static UnityWebRequest CreateAudioClipRequest(string uri, AudioType audioType,
            AudioLoadMode mode = AudioLoadMode.DecompressOnLoad)
        {
            var request = UnityWebRequestMultimedia.GetAudioClip(uri, audioType);
            if (request.downloadHandler is DownloadHandlerAudioClip handler)
                handler.compressed = mode == AudioLoadMode.CompressedInMemory;
            return request;
        }

        // The list is CLOSED by decision: MP3, WAV and OGG Vorbis, matching every file picker and
        // SafMimeTypes. Supporting a format is a decoder, a corpus of awkward files and a platform matrix,
        // not a switch line.

        /// <summary> The AudioType a filename's extension names, or UNKNOWN for anything outside the
        /// three supported formats. </summary>
        public static AudioType GetAudioTypeFromFileExtension(string extension)
        {
            return extension?.ToLower() switch
            {
                ".mp3" => AudioType.MPEG,
                ".wav" => AudioType.WAV,
                ".ogg" => AudioType.OGGVORBIS,
                _ => AudioType.UNKNOWN,
            };
        }

        /// <summary> Every extension this project loads audio from, lower case and dotted - what a
        /// picker filter or a refusal message is built from, so neither can drift from the switch
        /// above. </summary>
        public static readonly string[] SupportedAudioExtensions = { ".mp3", ".wav", ".ogg" };

        /// <summary> Whether a filename's extension names one of the three supported formats. </summary>
        public static bool IsSupportedAudioExtension(string extension) =>
            GetAudioTypeFromFileExtension(extension) != AudioType.UNKNOWN;

        /// <summary> The MIME twin of <see cref="GetAudioTypeFromFileExtension"/>, closed to the same
        /// three formats - a server naming a fourth is refused exactly as a file would be. </summary>
        public static AudioType GetAudioTypeFromMimeType(string mimeType)
        {
            return mimeType?.ToLower() switch
            {
                "application/mpeg" or "audio/mpeg" => AudioType.MPEG,     // MP3
                "application/mp3" or "audio/mp3" => AudioType.MPEG,
                "application/ogg" or "audio/ogg" => AudioType.OGGVORBIS,  // OGG
                "application/wav" or "audio/wav" => AudioType.WAV,        // WAV
                "application/x-wav" or "audio/x-wav" => AudioType.WAV,
                _ => AudioType.UNKNOWN,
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
                // ResourceType, not ResourceUriType. Nothing authored reaches here, so unknown is a bug, yet
                // it must not throw: this runs during teardown and would strand every resource after it.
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