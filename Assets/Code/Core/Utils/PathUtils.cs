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

        // A DELETION CANDIDATE, along with FileNames.CacheDirectory and everything under
        // BH.SDK.Services.Cache - see docs/issues/ROSLYN_PLAN.md. Nothing calls this any more: the
        // only caller was LevelCacheService, which is no longer registered, so no `cache/` folder is
        // created at runtime.
        //
        // ONE FLAT FOLDER, not a folder per level, and that is what made it disposable: every
        // payload named itself after a hash of its source plus that source's length and stamp (see
        // the SDK's LevelCachePool), so nothing had to be walked to decide what was stale and
        // deleting the whole directory was always safe.

        /// <summary> Where parsed levels were kept so the next load did not have to parse them.
        /// Unused - see the note above. </summary>
        public static DirectoryInfo GetLevelCacheDirectoryInfo()
        {
            var path = GetPath(BasePathType.PersistentData, FileNames.CacheDirectory);
            return new DirectoryInfo(Path.Combine(path, FileNames.LevelDirectory));
        }

        // A SIBLING OF levels/ AND backups/, never a child of a level folder, and for the reason
        // backups already are: what is in here describes the PLAYER, and a level folder is a
        // portable document that gets zipped, shared and deleted. Progress that travelled with a
        // level would arrive already won; progress kept inside one would die with it.
        //
        // The file is named by the LevelId, exactly as the level folder and the backups folder are.
        // A title is edited, translated and duplicated; an id is not.

        /// <summary> Where the player's own statistics live. </summary>
        public static DirectoryInfo GetStatisticsDirectoryInfo()
        {
            var path = GetPath(BasePathType.PersistentData, FileNames.StatisticsDirectory);
            return new DirectoryInfo(path);
        }

        /// <summary> The device-wide statistics file, relative to PersistentData - the form
        /// FileLoaderService.Load/Save take. </summary>
        public static string GetStatisticsFilePath()
            => Path.Combine(FileNames.StatisticsDirectory, FileNames.StatisticsFileName);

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

        // Resolves a base file name (no extension, e.g. "level"/"metadata"/a GUID) to whichever
        // serialized variant actually exists on disk, trying .json first (the default format) then
        // .bson - this is the "resolved at load time, not stored in the model" format-detection this
        // project uses for level/metadata/theme/effect files instead of a persisted format field.
        public static (FileInfo File, SerializationType Format)? FindDataFile(DirectoryInfo directory,
            string baseFileName)
        {
            var jsonFile = new FileInfo(Path.Combine(directory.FullName,
                baseFileName + SerializationType.Json.ToFileExtension()));
            if (jsonFile.Exists) return (jsonFile, SerializationType.Json);

            var bsonFile = new FileInfo(Path.Combine(directory.FullName,
                baseFileName + SerializationType.Bson.ToFileExtension()));
            if (bsonFile.Exists) return (bsonFile, SerializationType.Bson);

            return null;
        }

        // A SEPARATE PROBE RATHER THAN A THIRD BRANCH ABOVE, and what decides that is which
        // documents may be encrypted: only a LEVEL's. Themes, effects, shapes and prefabs are
        // library files shared across levels, and a protected one would be a file the library cannot
        // list - folding ".gpg" into FindDataFile would offer all twelve of its callers a state that
        // eleven of them can never be in.
        //
        // The INNER extension is what answers "which SerializationType is this": level.json.gpg is
        // json, level.bson.gpg is bson. That is exactly why the encrypted name keeps it (see
        // FileNames.EncryptedExtension) - a level.gpg would have thrown the answer away and needed a
        // header byte to get it back.

        /// <summary> Finds the encrypted twin of a document, if there is one. </summary>
        public static (FileInfo File, SerializationType Format)? FindProtectedDataFile(
            DirectoryInfo directory, string baseFileName)
        {
            // A level with no folder behind it - one the game ships - has no encrypted twin to find.
            // Its sibling IsLevelProtected has always been null-safe; this one was not, and answered
            // an unopenable level with a NullReferenceException across the loading screen.
            if (directory is not { Exists: true }) return null;

            var jsonFile = new FileInfo(Path.Combine(directory.FullName,
                baseFileName + SerializationType.Json.ToFileExtension() + FileNames.EncryptedExtension));
            if (jsonFile.Exists) return (jsonFile, SerializationType.Json);

            var bsonFile = new FileInfo(Path.Combine(directory.FullName,
                baseFileName + SerializationType.Bson.ToFileExtension() + FileNames.EncryptedExtension));
            if (bsonFile.Exists) return (bsonFile, SerializationType.Bson);

            return null;
        }

        /// <summary> Whether this level's own document is protected. One file probe, so a level
        /// browser can draw the lock without reading anything. </summary>
        // WHICH OF A LEVEL'S FILES ARE ITS DOCUMENTS, as opposed to the media they reference. Both
        // callers copy a level's files somewhere and must leave these two out, for the same reason:
        // the documents are written from the MODEL at the destination - with a fresh id, a new name,
        // a different format - so copying the source's own copies over them would put the originals
        // back. It moved here from LevelPackageService once a second caller needed it.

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

        // Two things here are the fix for "it opens the parent and highlights the folder instead of
        // opening it", and both look like details until one of them is wrong:
        //
        // - EditorUtility.RevealInFinder REVEALS - it selects the target inside its parent, which is
        //   right for a file and wrong for every caller here, since all of them mean "show me what is
        //   inside". The Editor branch is gone entirely; the Editor takes the same OS call a build
        //   does, picked by the *_EDITOR_* platform defines.
        // - explorer.exe does not accept forward slashes. Unity's own paths (Application
        //   .persistentDataPath) are forward-slashed, and handing one over silently opens the user's
        //   Documents folder rather than failing, so the separators are normalized first.

        /// <summary> Opens a folder in the OS file explorer (Explorer/Finder/xdg-open). </summary>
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
            System.Diagnostics.Process.Start("explorer.exe", $"\"{fullPath.Replace('/', '\\')}\"");
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            System.Diagnostics.Process.Start("open", $"\"{fullPath}\"");
#elif UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
            System.Diagnostics.Process.Start("xdg-open", $"\"{fullPath}\"");
#endif
        }
    }
}