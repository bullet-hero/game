using System;
using System.IO;
using BH.SDK.Models.Enum.Resources;
using Core.Models;
using Core.Services;
using Core.Services.Registries;
using LightSide;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Core.Utils
{
    public static class ResourceUtils
    {
        public static string FilePathToUri(string path) => $"file://{path}";

        public static ResourceContext CreateContext(LevelMetaInfo metaInfo)
        {
            return new ResourceContext(metaInfo.LevelDirectory.Name);
        }
        public static ResourceContext CreateContext(DirectoryInfo levelDirectory)
        {
            return new ResourceContext(levelDirectory.Name);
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
                default: throw new ArgumentOutOfRangeException();
            }
        }
    }
}