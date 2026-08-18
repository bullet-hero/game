using System.IO;
using BH.Core.Utils;
using BH.SDK.Generators.External;
using BH.SDK.Interop;
using BH.SDK.Interop.AfterBeat;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.Shared.Logging;

namespace BH.Services.GameEditor.Services
{
    // The SDK reads no files, deliberately, so everything about an Afterbeat level folder that
    // involves a disk lives here: finding the documents inside it, reading them as text, copying the
    // song across, and writing a folder back out.
    //
    // Which files a folder holds is PROBED rather than assumed, and that is not defensive coding -
    // the wiki page describing a level folder is a stub, so the names below were recovered from
    // Afterbeat's own changelog pages. A folder that spells one of them differently should import
    // anyway, minus whatever was not found.

    /// <summary>
    /// Reading and writing Afterbeat level folders on disk - the half of the interop the SDK cannot
    /// do.
    /// </summary>
    public class AfterBeatFolderService
    {
        /// <summary> The level document Afterbeat writes. </summary>
        public const string LevelFileName = "level.vgd";

        /// <summary> Afterbeat's own metadata file name is not documented anywhere; the extension
        /// is, so any file carrying it is taken as the metadata. </summary>
        public const string MetaExtension = ".vgm";

        /// <summary> Cover art, from version 3.0 onwards. </summary>
        public const string LogoFileName = "level.jpg";

        // A real workshop folder ships its cover as cover.jpg, not as the level.jpg the changelog
        // pages name - so probing for one name alone imports a level with no art at all. Both are
        // tried, in the order a newer file wins, and the one this project writes back is still
        // LogoFileName: an export has to pick one, and the documented name is the one to pick.
        private static readonly string[] LogoFileNames = { LogoFileName, "cover.jpg" };

        private static readonly string[] AudioExtensions = { ".ogg", ".mp3", ".wav" };

        private readonly FileSystemService _fileSystem;

        public AfterBeatFolderService(FileSystemService fileSystem)
        {
            _fileSystem = fileSystem;
        }

        public bool IsSupported => _fileSystem.IsSupported;

        #region Reading

        /// <summary> Opens a folder picker and fills the generator's input from what it finds.
        /// Returns false when the author cancelled or the folder held no level document. </summary>
        public bool TryPickAndRead(IAfterBeatLevelInput input)
        {
            var folder = _fileSystem.PickFolder("Select an Afterbeat level folder");
            return !string.IsNullOrEmpty(folder) && TryRead(folder, input);
        }

        /// <summary> Fills the generator's input from a folder already chosen. </summary>
        public bool TryRead(string folder, IAfterBeatLevelInput input)
        {
            if (input == null || string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return false;

            var levelPath = Path.Combine(folder, LevelFileName);
            if (!File.Exists(levelPath))
            {
                // A folder with no level document is the one case worth refusing outright: there is
                // nothing to import, and importing the metadata alone would produce an empty level
                // wearing somebody else's name.
                BHLogger.LogWarning<AfterBeatFolderService>($"No {LevelFileName} in '{folder}'.");
                return false;
            }

            input.SourceFolder = folder;
            input.LevelJson = ReadOrEmpty(levelPath);
            input.MetaJson = ReadOrEmpty(FindByExtension(folder, MetaExtension));
            input.AudioFileName = FileNameOrEmpty(FindAudio(folder));
            return !string.IsNullOrEmpty(input.LevelJson);
        }

        /// <summary> Copies the song and the cover art into the level folder the import just
        /// created. Called after the level exists, since that is when the folder does. </summary>
        public void CopyResources(string sourceFolder, LevelId levelId)
        {
            if (string.IsNullOrEmpty(sourceFolder) || !Directory.Exists(sourceFolder)) return;

            var target = PathUtils.GetLevelDirectoryInfo(levelId);
            target.Create();

            CopyIfPresent(FindAudio(sourceFolder), target.FullName);
            CopyIfPresent(FindLogo(sourceFolder),
                Path.Combine(target.FullName, FileNames.LogoFileNameJpg));
        }

        #endregion

        #region Writing

        /// <summary> Opens a folder picker and writes the level into it. Returns the folder written
        /// to, or null when the author cancelled. </summary>
        public string PickAndWrite(Level level, LevelMeta meta, out InteropReport report)
        {
            report = null;

            var folder = _fileSystem.PickFolder("Choose where to write the Afterbeat level folder");
            if (string.IsNullOrEmpty(folder)) return null;

            return Write(folder, level, meta, out report) ? folder : null;
        }

        /// <summary> Writes both documents into an existing folder. The song is NOT copied - this
        /// format has no reference to it, so whichever file the author puts beside the level is the
        /// one it plays, and guessing which of several audio resources that should be would be
        /// guessing. </summary>
        public bool Write(string folder, Level level, LevelMeta meta, out InteropReport report)
        {
            var exported = AfterBeatInterop.ExportLevel(level, meta);
            report = exported.Report;

            if (string.IsNullOrEmpty(exported.LevelJson)) return false;

            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, LevelFileName), exported.LevelJson);
                if (!string.IsNullOrEmpty(exported.MetaJson))
                    File.WriteAllText(Path.Combine(folder, "metadata" + MetaExtension), exported.MetaJson);

                // Afterbeat reads the cover from beside the level document rather than out of the
                // metadata, so the file itself is the only way to carry one across. Its own reader
                // wants a .jpg, so a level whose art is the .png this project prefers travels
                // without one rather than with a mislabelled file.
                CopyIfPresent(FindFirst(PathUtils.GetLevelDirectoryInfo(meta.LevelId).FullName,
                    FileNames.LogoFileNameJpg), Path.Combine(folder, LogoFileName));
                return true;
            }
            catch (IOException exception)
            {
                BHLogger.LogError<AfterBeatFolderService>($"Could not write to '{folder}': {exception.Message}");
                return false;
            }
        }

        /// <summary> Writes one document beside a name the author picks. Used for a single theme or
        /// prefab, which Afterbeat keeps in libraries of its own rather than in a level. </summary>
        public bool WriteDocument(string folder, string fileName, string json)
        {
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(json)) return false;

            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, fileName), json);
                return true;
            }
            catch (IOException exception)
            {
                BHLogger.LogError<AfterBeatFolderService>($"Could not write '{fileName}': {exception.Message}");
                return false;
            }
        }

        /// <summary> Opens a file picker for one standalone Afterbeat document and hands back its
        /// text. Themes and prefabs are shared as single files there, outside any level folder. </summary>
        public string PickAndReadDocument(string title, string extensionWithoutDot)
        {
            var path = _fileSystem.OpenFile(title, extensionWithoutDot);
            return string.IsNullOrEmpty(path) ? null : ReadOrEmpty(path);
        }

        /// <summary> Picks a folder to write standalone documents into. </summary>
        public string PickFolder(string title) => _fileSystem.PickFolder(title);

        #endregion

        #region Probing

        private static string FindLogo(string folder) => FindFirst(folder, LogoFileNames);

        private static string FindFirst(string folder, params string[] fileNames)
        {
            foreach (var name in fileNames)
            {
                var path = Path.Combine(folder, name);
                if (File.Exists(path)) return path;
            }
            return null;
        }

        private static string FindAudio(string folder)
        {
            foreach (var extension in AudioExtensions)
            {
                var found = FindByExtension(folder, extension);
                if (!string.IsNullOrEmpty(found)) return found;
            }
            return null;
        }

        private static string FindByExtension(string folder, string extension)
        {
            foreach (var file in Directory.EnumerateFiles(folder))
                if (string.Equals(Path.GetExtension(file), extension, System.StringComparison.OrdinalIgnoreCase))
                    return file;
            return null;
        }

        private static string ReadOrEmpty(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return string.Empty;

            try
            {
                return File.ReadAllText(path);
            }
            catch (IOException exception)
            {
                BHLogger.LogWarning<AfterBeatFolderService>($"Could not read '{path}': {exception.Message}");
                return string.Empty;
            }
        }

        private static string FileNameOrEmpty(string path)
            => string.IsNullOrEmpty(path) ? string.Empty : Path.GetFileName(path);

        private static void CopyIfPresent(string sourcePath, string targetPathOrFolder)
        {
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath)) return;

            var target = Directory.Exists(targetPathOrFolder)
                ? Path.Combine(targetPathOrFolder, Path.GetFileName(sourcePath))
                : targetPathOrFolder;

            try
            {
                File.Copy(sourcePath, target, true);
            }
            catch (IOException exception)
            {
                BHLogger.LogWarning<AfterBeatFolderService>(
                    $"Could not copy '{sourcePath}': {exception.Message}");
            }
        }

        #endregion
    }
}
