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
        
        // Every audio request in the project is built here rather than at the two call sites, so the
        // two loaders cannot disagree about it - but WHICH mode is AudioLoadPlanner's answer, not
        // this method's. It used to be decided here, unconditionally compressed, and that is what
        // took the editor's waveform and its scrubbing away without a word.
        //
        // DownloadHandlerAudioClip defaults to DecompressOnLoad: the whole file is decoded to PCM on
        // the MAIN thread the moment the request completes (it shows up as SoundManager.LoadFMODSound -
        // Unity's own audio backend, nothing to do with the FMOD Studio integration), and the PCM then
        // sits in memory. An 8.6 MB Vorbis track measured ~316 ms of that spike and roughly 90 MB
        // resident, and a 4.2 MB MP3 measured 385 ms against 4 ms on a device. CompressedInMemory
        // keeps the compressed bytes instead and lets the audio thread decode as it plays: no spike,
        // an order of magnitude less memory - which matters most on the mobile targets - and the cost
        // moves to READING the samples and to seeking, which is precisely where the editor lives:
        // AudioClip.GetData answers nothing at all, and a seek lands on the nearest packet.
        // Streaming would be cheaper again on memory and is deliberately NOT used: a streamed clip
        // cannot be played by two sources at once, and seeking it is the most expensive of the three,
        // which is the wrong trade for an editor whose timeline is scrubbed by hand.

        /// <summary> Builds an audio request under the mode the caller's context resolved to. </summary>
        public static UnityWebRequest CreateAudioClipRequest(string uri, AudioType audioType,
            AudioLoadMode mode = AudioLoadMode.DecompressOnLoad)
        {
            var request = UnityWebRequestMultimedia.GetAudioClip(uri, audioType);
            if (request.downloadHandler is DownloadHandlerAudioClip handler)
                handler.compressed = mode == AudioLoadMode.CompressedInMemory;
            return request;
        }

        // THE LIST IS CLOSED, AND THAT IS A DECISION RATHER THAN WHAT THE ENGINE HAPPENS TO DO.
        // Three formats are supported - MP3, WAV and OGG Vorbis - and everything else is refused,
        // including the alternative extensions of those same three: .mp2 is a different codec
        // entirely, and .wave/.oga name formats already listed and are simply not offered. Every
        // file picker in the project already filters to exactly "wav,mp3,ogg" and SafMimeTypes knows
        // exactly those three, so this closes the one door left open - a level file naming a track
        // by hand.
        //
        // Supporting a format is not a line in a switch: it is a decoder, a corpus of awkward real
        // files and a platform matrix, and the tracker, console and AAC entries that used to be here
        // had none of the three behind them.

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