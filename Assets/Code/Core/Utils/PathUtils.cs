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
        // The root of every persisted save (settings.json, levels/, resources/) - what "Open Game
        // Folder" opens, as opposed to GetLevelDirectoryInfo() which is scoped to just the levels/
        // subfolder and GetLevelDirectoryInfo(levelId) to one level's own folder ("Open Level Folder").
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

        // Sibling of levels/, never a child of one level's folder - see FileNames.BackupsDirectory
        // for why. The per-level folder is named by the level ID rather than by its title: a title is
        // edited, translated and duplicated, an ID is not, so the copies stay findable.
        public static DirectoryInfo GetBackupsDirectoryInfo()
        {
            var path = GetPath(BasePathType.PersistentData, FileNames.BackupsDirectory);
            return new DirectoryInfo(path);
        }

        public static DirectoryInfo GetBackupsDirectoryInfo(LevelId levelId)
        {
            var directoryPath = GetPath(BasePathType.PersistentData, FileNames.BackupsDirectory);
            directoryPath = Path.Combine(directoryPath, levelId.value.ToString());
            return new DirectoryInfo(directoryPath);
        }

        // Sibling of levels/ and backups/, named by level id for the same reasons - see
        // FileNames.RecordingsDirectory. The layout INSIDE a level's folder is Services.GameEditor's
        // RecordingPaths.

        public static DirectoryInfo GetRecordingsDirectoryInfo()
        {
            var path = GetPath(BasePathType.PersistentData, FileNames.RecordingsDirectory);
            return new DirectoryInfo(path);
        }

        public static DirectoryInfo GetRecordingsDirectoryInfo(LevelId levelId)
        {
            var directoryPath = GetPath(BasePathType.PersistentData, FileNames.RecordingsDirectory);
            directoryPath = Path.Combine(directoryPath, levelId.value.ToString());
            return new DirectoryInfo(directoryPath);
        }

        // A SIBLING of levels/ and backups/, never inside a level folder: it describes the PLAYER, and a
        // level folder is a portable document (zipped, shared, deleted). Named by LevelId, not the title.

        /// <summary> Where the player's own statistics live. </summary>
        public static DirectoryInfo GetStatisticsDirectoryInfo()
        {
            var path = GetPath(BasePathType.PersistentData, FileNames.StatisticsDirectory);
            return new DirectoryInfo(path);
        }

        /// <summary> Where the player's avatar skins and the selection live, beside levels/. </summary>
        public static DirectoryInfo GetSkinsDirectoryInfo()
            => new(GetPath(BasePathType.PersistentData, FileNames.SkinsDirectory));

        /// <summary> The device-wide statistics file, relative to PersistentData - the form
        /// FileLoaderService.Load/Save take. </summary>
        public static string GetStatisticsFilePath()
            => Path.Combine(FileNames.StatisticsDirectory, FileNames.StatisticsFileName);

        /// <summary> When each achievement unlocked, in the same relative form. </summary>
        public static string GetAchievementsFilePath()
            => Path.Combine(FileNames.StatisticsDirectory, FileNames.AchievementsFileName);

        /// <summary> One level's statistics file, in the same relative form. </summary>
        public static string GetLevelStatisticsFilePath(LevelId levelId)
            => Path.Combine(FileNames.StatisticsDirectory,
                levelId.value + SerializationType.Json.ToFileExtension());

        // The probe a level browser uses before reading anything: most levels in a folder have
        // never been played, and opening a file per row to discover that is the cost this avoids.

        /// <summary> One level's statistics file, for an existence check. </summary>
        public static FileInfo GetLevelStatisticsFile(LevelId levelId)
            => new(GetPath(BasePathType.PersistentData, GetLevelStatisticsFilePath(levelId)));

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

        public static DirectoryInfo GetShapesDirectoryInfo()
        {
            var path = GetPath(BasePathType.PersistentData, FileNames.ResourcesDirectory, FileNames.ShapesDirectory);
            return new DirectoryInfo(path);
        }

        public static DirectoryInfo GetPrefabsDirectoryInfo()
        {
            var path = GetPath(BasePathType.PersistentData, FileNames.ResourcesDirectory, FileNames.PrefabsDirectory);
            return new DirectoryInfo(path);
        }

        /// <summary> resources/collections/ - the player's own resource collections, one folder each,
        /// beside the personal library's four kind folders. </summary>
        public static DirectoryInfo GetCollectionsDirectoryInfo()
        {
            var path = GetPath(BasePathType.PersistentData, FileNames.ResourcesDirectory,
                FileNames.CollectionsDirectory);
            return new DirectoryInfo(path);
        }

        // Resolved at load time, not stored in the model. Which format wins when two exist is
        // SerializationTypeExtensions.ProbeOrder's answer: a new format must not need edits here.
        public static (FileInfo File, SerializationType Format)? FindDataFile(DirectoryInfo directory,
            string baseFileName)
        {
            var order = SerializationTypeExtensions.ProbeOrder;
            for (var i = 0; i < order.Count; i++)
            {
                var format = order[i];
                var file = new FileInfo(Path.Combine(directory.FullName,
                    baseFileName + format.ToFileExtension()));
                if (file.Exists) return (file, format);
            }

            return null;
        }

        // A separate probe: only a LEVEL document may be encrypted, so ".gpg" in FindDataFile would offer
        // eleven of twelve callers a state they cannot be in. The INNER extension names the format
        // (level.json.gpg is json) - see FileNames.EncryptedExtension.

        /// <summary> Finds the encrypted twin of a document, if there is one. </summary>
        public static (FileInfo File, SerializationType Format)? FindProtectedDataFile(
            DirectoryInfo directory, string baseFileName)
        {
            // A level with no folder behind it - one the game ships - has no encrypted twin to find.
            // Its sibling IsLevelProtected has always been null-safe; this one was not, and answered
            // an unopenable level with a NullReferenceException across the loading screen.
            if (directory is not { Exists: true }) return null;

            var order = SerializationTypeExtensions.ProbeOrder;
            for (var i = 0; i < order.Count; i++)
            {
                var format = order[i];
                var file = new FileInfo(Path.Combine(directory.FullName,
                    baseFileName + format.ToFileExtension() + FileNames.EncryptedExtension));
                if (file.Exists) return (file, format);
            }

            return null;
        }

        /// <summary> Whether this level's own document is protected. One file probe, so a level
        /// browser can draw the lock without reading anything. </summary>
        // The documents, as opposed to the media they reference: copies leave them out because they are
        // written from the MODEL at the destination (new id, name, format), and the source's would win.

        /// <summary> Whether this file is level.* or metadata.*, encrypted or not. </summary>
        public static bool IsLevelDocument(string path)
        {
            var name = Path.GetFileName(path);
            if (string.IsNullOrEmpty(name)) return false;

            if (name.EndsWith(FileNames.EncryptedExtension, StringComparison.Ordinal))
                name = name[..^FileNames.EncryptedExtension.Length];

            var stem = Path.GetFileNameWithoutExtension(name);
            return string.Equals(stem, FileNames.LevelFileBaseName, StringComparison.Ordinal)
                   || string.Equals(stem, FileNames.MetadataFileBaseName, StringComparison.Ordinal);
        }

        public static bool IsLevelProtected(DirectoryInfo levelDirectory) =>
            levelDirectory is { Exists: true }
            && FindProtectedDataFile(levelDirectory, FileNames.LevelFileBaseName) != null;

        /// <summary> Whether this folder holds a level document, plain or encrypted. False for no
        /// folder. </summary>
        public static bool HasLevelDocument(DirectoryInfo levelDirectory) =>
            levelDirectory is { Exists: true }
            && (FindDataFile(levelDirectory, FileNames.LevelFileBaseName) != null
                || FindProtectedDataFile(levelDirectory, FileNames.LevelFileBaseName) != null);

        // The level DOCUMENT, not the folder (any touched file moves it) and not metadata.json (also written
        // by rename and LevelDurationSyncService): when the author last WORKED on it. Default sorts last.

        /// <summary> When this level's own document was last written, or default for a level the
        /// game ships. One file probe, during the scan that is already walking this folder. </summary>
        public static DateTime GetLevelModifiedUtc(DirectoryInfo levelDirectory)
        {
            if (levelDirectory is not { Exists: true }) return default;

            var file = FindDataFile(levelDirectory, FileNames.LevelFileBaseName)
                       ?? FindProtectedDataFile(levelDirectory, FileNames.LevelFileBaseName);

            return file?.File.LastWriteTimeUtc ?? default;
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

        // Windows/Mac/Linux (+ Editor) only, the gate FileSystemService.IsSupported delegates to; in Core so
        // Services.Shared (ErrorView) can use it without depending upward.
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

        // Application.OpenURL, never System.Diagnostics.Process: Docs/Architecture/FILE_IO.md
        // Windows takes the raw path (ShellExecuteW wants a FILE), the rest a file:// URI (NSURL needs one).
        // Cannot throw, and OpenURL reports nothing: only the two checks in front of it can speak.

        /// <summary> Opens a folder in the OS file explorer (Explorer/Finder/xdg-open). Never throws;
        /// a refusal before the call is logged, and the call itself reports nothing. </summary>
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

            var fullPath = Path.GetFullPath(path);

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            Application.OpenURL(fullPath.Replace('/', '\\'));
#else
            string url;
            try
            {
                url = new Uri(fullPath).AbsoluteUri;
            }
            catch (Exception exception)
            {
                // Only a path `Uri` refuses to describe reaches this - it is not the launch failing.
                BHLogger.LogWarning($"Can't address folder '{path}': {exception.Message}");
                return;
            }

            Application.OpenURL(url);
#endif
        }
    }
}