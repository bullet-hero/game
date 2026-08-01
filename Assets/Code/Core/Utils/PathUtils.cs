using System;
using System.IO;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization.Serializers;
using BH.Shared.Logging;
using UnityEngine;

namespace BH.Core.Utils
{
    public enum BasePathType
    {
        None = 0,
        StreamingAssets = 1,
        PersistentData = 2,
        Data = 3,
    }
    
    public static class PathUtils
    {
        // The root of every persisted save (levels/, resources/) - what "Open Save Folder" should
        // reveal, as opposed to GetLevelDirectoryInfo() which is scoped to just the levels/ subfolder.
        public static DirectoryInfo GetSaveRootDirectoryInfo()
        {
            return new DirectoryInfo(Application.persistentDataPath);
        }

        public static DirectoryInfo GetLevelDirectoryInfo()
        {
            var path = GetPath(BasePathType.PersistentData, FileNames.LevelDirectory);
            return new DirectoryInfo(path);
        }
        public static DirectoryInfo GetLevelDirectoryInfo(LevelId levelId)
        {
            var directoryPath = GetPath(BasePathType.PersistentData, FileNames.LevelDirectory);
            directoryPath = Path.Combine(directoryPath, levelId.value.ToString());
            return new DirectoryInfo(directoryPath);
        }

        public static DirectoryInfo GetThemesDirectoryInfo()
        {
            var path = GetPath(BasePathType.PersistentData, FileNames.ResourcesDirectory, FileNames.ThemesDirectory);
            return new DirectoryInfo(path);
        }
        public static DirectoryInfo GetEffectsDirectoryInfo()
        {
            var path = GetPath(BasePathType.PersistentData, FileNames.ResourcesDirectory, FileNames.EffectsDirectory);
            return new DirectoryInfo(path);
        }
        public static DirectoryInfo GetCollidersDirectoryInfo()
        {
            var path = GetPath(BasePathType.PersistentData, FileNames.ResourcesDirectory, FileNames.CollidersDirectory);
            return new DirectoryInfo(path);
        }
        public static DirectoryInfo GetPrefabsDirectoryInfo()
        {
            var path = GetPath(BasePathType.PersistentData, FileNames.ResourcesDirectory, FileNames.PrefabsDirectory);
            return new DirectoryInfo(path);
        }

        // Resolves a base file name (no extension, e.g. "level"/"metadata"/a GUID) to whichever
        // serialized variant actually exists on disk, trying .json first (the default format) then
        // .bson - this is the "resolved at load time, not stored in the model" format-detection this
        // project uses for level/metadata/theme/effect files instead of a persisted format field.
        public static (FileInfo File, SerializationType Format)? FindDataFile(DirectoryInfo directory, string baseFileName)
        {
            var jsonFile = new FileInfo(Path.Combine(directory.FullName, baseFileName + SerializationType.Json.ToFileExtension()));
            if (jsonFile.Exists) return (jsonFile, SerializationType.Json);

            var bsonFile = new FileInfo(Path.Combine(directory.FullName, baseFileName + SerializationType.Bson.ToFileExtension()));
            if (bsonFile.Exists) return (bsonFile, SerializationType.Bson);

            return null;
        }

        public static string GetPath(BasePathType basePathType, string path)
        {
            return basePathType switch
            {
                BasePathType.None => path,
                BasePathType.StreamingAssets => Path.Combine(Application.streamingAssetsPath, path),
                BasePathType.PersistentData => Path.Combine(Application.persistentDataPath, path),
                BasePathType.Data => Path.Combine(Application.dataPath, path),
                _ => throw new ArgumentOutOfRangeException(nameof(basePathType), basePathType, null)
            };
        }
        public static string GetPath(BasePathType basePathType, string path1, string path2)
        {
            return basePathType switch
            {
                BasePathType.None => Path.Combine(path1, path2),
                BasePathType.StreamingAssets => Path.Combine(Application.streamingAssetsPath, path1, path2),
                BasePathType.PersistentData => Path.Combine(Application.persistentDataPath, path1, path2),
                BasePathType.Data => Path.Combine(Application.dataPath, path1, path2),
                _ => throw new ArgumentOutOfRangeException(nameof(basePathType), basePathType, null)
            };
        }
        public static string GetPath(BasePathType basePathType, string path1, string path2, string path3)
        {
            return basePathType switch
            {
                BasePathType.None => Path.Combine(path1, path2, path3),
                BasePathType.StreamingAssets => Path.Combine(Application.streamingAssetsPath, path1, path2, path3),
                BasePathType.PersistentData => Path.Combine(Application.persistentDataPath, path1, path2, path3),
                BasePathType.Data => Path.Combine(Application.dataPath, path1, path2, path3),
                _ => throw new ArgumentOutOfRangeException(nameof(basePathType), basePathType, null)
            };
        }

        // Windows/Mac/Linux (+ Editor) only - same platform gate as FileSystemService.IsSupported
        // (Services.GameEditor), which delegates its own OpenFolder here. Lives in Core so
        // Services.Shared (ErrorView's "Open Reports Folder") can use it too, without depending
        // upward on Services.GameEditor.
        public static bool CanOpenFolder
        {
            get
            {
#if UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX || UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary> Reveals a folder in the OS file explorer (Explorer/Finder/xdg-open). </summary>
        public static void OpenFolder(string path)
        {
            if (!CanOpenFolder)
            {
                BHLogger.LogWarning("No native folder access on this platform (Windows/Mac/Linux only).");
                return;
            }
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
            {
                BHLogger.LogWarning($"Can't open folder, doesn't exist: {path}");
                return;
            }

#if UNITY_EDITOR
            UnityEditor.EditorUtility.RevealInFinder(path);
#elif UNITY_STANDALONE_WIN
            System.Diagnostics.Process.Start("explorer.exe", $"\"{path}\"");
#elif UNITY_STANDALONE_OSX
            System.Diagnostics.Process.Start("open", $"\"{path}\"");
#elif UNITY_STANDALONE_LINUX
            System.Diagnostics.Process.Start("xdg-open", $"\"{path}\"");
#endif
        }
    }
}