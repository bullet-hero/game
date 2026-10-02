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

        /// <summary> resources/collections/ - the player's own resource collections, one folder each,
        /// beside the personal library's four kind folders. </summary>
        public static DirectoryInfo GetCollectionsDirectoryInfo()
        {
            var path = GetPath(BasePathType.PersistentData, FileNames.ResourcesDirectory, FileNames.CollectionsDirectory);
            return new DirectoryInfo(path);
        }

        // Resolves a base file name (no extension, e.g. "level"/"metadata"/a GUID) to whichever
        // serialized variant actually exists on disk - this is the "resolved at load time, not stored
        // in the model" format-detection this project uses for level/metadata/theme/effect files
        // instead of a persisted format field.
        //
        // WHICH FORMAT WINS WHEN TWO EXIST is SerializationTypeExtensions.ProbeOrder's answer and not
        // this file's. It was two hand-written branches here and two more below, plus a third pair in
        // the SDK's archive reader, so a format added to the enum resolved to "no file" until all
        // three were found.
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

        // A SEPARATE PROBE RATHER THAN A THIRD BRANCH ABOVE, and what decides that is which
        // documents may be encrypted: only a LEVEL's. Themes, effects, shapes and prefabs are
        // library files shared across levels, and a protected one would be a file the library cannot
        // list - folding ".gpg" into FindDataFile would offer all twelve of its callers a state that
        // eleven of them can never be in.
        //
        // The INNER extension is what answers "which SerializationType is this": level.json.gpg is
        // json, level.blob.gpg is blob. That is exactly why the encrypted name keeps it (see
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
        // WHICH OF A LEVEL'S FILES ARE ITS DOCUMENTS, as opposed to the media they reference. Both
        // callers copy a level's files somewhere and must leave these two out, for the same reason:
        // the documents are written from the MODEL at the destination - with a fresh id, a new name,
        // a different format - so copying the source's own copies over them would put the originals
        // back. It moved here from LevelArchiveService once a second caller needed it.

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

        // THE LEVEL DOCUMENT, NOT THE FOLDER AND NOT THE METADATA, and each exclusion is the answer
        // to "when did the author last WORK on this". A folder's own timestamp moves when any file
        // in it is touched - a cover swapped, an autosave written, a song reimported - and on some
        // filesystems does not move at all for a rewrite of a file already in it. metadata.json is
        // written by the same Save, but also by a rename and by LevelDurationSyncService, so it says
        // "something about this level changed" rather than "this level was edited".
        //
        // Null-safe for a level with no folder behind it - one the game ships - exactly like the two
        // probes above; the default DateTime it answers with is what sorts such a level last.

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

        // IT DOES NOT GO THROUGH System.Diagnostics.Process, AND THAT IS THE WHOLE POINT OF THIS
        // METHOD. Two versions did, and both failed in a PLAYER while working perfectly in the
        // Editor - explorer.exe launched with `UseShellExecute` on, and then the same call with it
        // off, which the comment this replaced claimed had fixed it. Measured, out of a shipped
        // Windows build's own log:
        //
        //   [Launch]: Can't open folder 'C:/Users/.../Bullet Hero':
        //   ApplicationName='C:/Windows/explorer.exe', CommandLine='"C:/Users/.../Bullet Hero"',
        //   CurrentDirectory='', Native error= Success
        //
        // A Win32Exception whose native error is `Success` is Mono failing to map a CreateProcess
        // failure at all, and that is the shape `System.Diagnostics.Process` has in an IL2CPP player
        // under this project's `NET_Standard_2_0` profile - the same profile that leaves
        // `Microsoft.Win32.Registry` unreachable (root CLAUDE.md, "Build specifications"). Whether
        // the shell is used, which executable is named and how the argument is quoted are all
        // downstream of that: the type is not usable here, so nothing may be built on it.
        //
        // `Application.OpenURL` is Unity's own per-platform implementation of exactly this call -
        // ShellExecute on Windows, NSWorkspace on macOS, xdg-open on Linux - so the three platform
        // branches this replaced are gone along with the process they were written around, and so is
        // the Editor's separate answer: the Editor takes the same call a build does.
        //
        // WINDOWS TAKES THE RAW PATH AND EVERYONE ELSE TAKES A `file://` URI, which is the one
        // branch left and the one that has to stay. Unity's Windows implementation hands the string
        // to `ShellExecuteW(NULL, "open", ...)`, whose argument is a FILE rather than a command
        // line - so a path with a space in it (every `Application.persistentDataPath` here:
        // ".../LocalLow/vertoker/Bullet Hero") needs no quoting and no escaping, and Explorer is
        // what the shell resolves a folder to. A `file://` URI works there too, but only as long as
        // nothing has taken the `file:` protocol over, and a browser opening the level folder is a
        // failure nobody would attribute to this line. macOS is the opposite case and is what makes
        // the URI necessary at all: Unity passes the string to `NSURL URLWithString:`, which answers
        // null for a bare POSIX path. `Uri.AbsoluteUri` is the conversion that escapes it correctly.
        //
        // IT STILL CANNOT THROW, for the reason it never could: the folder is one the player could
        // have reached themselves, and an OS declining to open a file manager must not surface as an
        // unhandled exception out of a UI callback. `Application.OpenURL` REPORTS NOTHING AT ALL -
        // it returns void and swallows a refusal - so a failure past this point is silent by
        // construction, and the two checks in front of it are the only ones that can still speak.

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