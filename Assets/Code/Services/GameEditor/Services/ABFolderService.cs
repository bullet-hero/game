using BH.Services.Shared.Storage;
using System.IO;
using BH.Core.Utils;
using BH.SDK.Generators.External;
using BH.SDK.Interop;
using BH.SDK.Interop.AfterBeat;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Resources;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.Services
{
    // Everything about an Afterbeat level folder that involves a disk lives here: finding the
    // documents inside it, reading them as text, copying the song across, and writing a folder back
    // out. Not because the SDK cannot read a file - Services/Content does, and the level archive
    // pipeline reads and writes whole archives - but because WHICH files an Afterbeat folder holds
    // is undocumented and differs per level, so probing it is the consumer's job.
    //
    // Which files a folder holds is PROBED rather than assumed, and that is not defensive coding -
    // the wiki page describing a level folder is a stub, so the names below were recovered from
    // Afterbeat's own changelog pages. A folder that spells one of them differently should import
    // anyway, minus whatever was not found.

    /// <summary>
    /// Reading and writing Afterbeat level folders on disk - the half of the interop the SDK cannot
    /// do.
    /// </summary>
    public class ABFolderService
    {
        /// <summary> The level document Afterbeat writes. </summary>
        public const string LevelFileName = "level.vgd";

        /// <summary> Afterbeat's own metadata file name is not documented anywhere; the extension
        /// is, so any file carrying it is taken as the metadata. </summary>
        public const string MetaExtension = ".vgm";

        /// <summary> Cover art, and the name an export writes. The source game looks for this one
        /// FIRST - its own end screen says so when it finds neither ("found no cover.jpg or
        /// level.jpg in ...") - and it is what a real workshop folder ships. </summary>
        public const string CoverFileName = "cover.jpg";

        /// <summary> The name the changelog pages document instead. Still read, never written. </summary>
        public const string LegacyCoverFileName = "level.jpg";

        // Probed in the source game's own order, plus the .png spellings a hand-made folder can
        // carry. Which of them a folder uses stops mattering the moment it is copied: the level ends
        // up with whichever of the two reserved names its bytes call for, and with its metadata
        // pointing there (see CopyLogo).
        private static readonly string[] LogoFileNames =
        {
            CoverFileName, LegacyCoverFileName,
            FileNames.LogoName + ".png", FileNames.LogoName + ".jpg",
        };

        private static readonly string[] AudioExtensions = { ".ogg", ".mp3", ".wav" };

        private readonly FileSystemService _fileSystem;
        private readonly ILocalizedText _text;

        public ABFolderService(FileSystemService fileSystem, ILocalizedText text)
        {
            _fileSystem = fileSystem;
            _text = text;
        }

        // `CanUseRawPaths`, NOT `CanPickFile`. Everything below reads and writes an Afterbeat
        // folder with `Directory.EnumerateFiles`, `File.ReadAllText`, `File.WriteAllText` and
        // `File.Copy` - the SDK's `Interop/AfterBeat` deliberately reads no files, so probing an
        // undocumented folder layout is this side's job and it is expressed in paths throughout.
        // On Android a picker answers with a document uri and none of that works, so the honest
        // answer is that this whole interop is unavailable there until it is rewritten against
        // `IContentStore` - which is a rewrite of the class, not a patch.

        /// <summary> False wherever a picked location is not a real path - Android, iOS, WebGL. </summary>
        public bool IsSupported => _fileSystem.CanUseRawPaths;

        #region Reading

        /// <summary> Opens a folder picker and fills the generator's input from what it finds.
        /// Returns false when the author cancelled or the folder held no level document. </summary>
        public async UniTask<bool> TryPickAndReadAsync(IABLevelInput input)
        {
            if (!IsSupported) return false;

            var folder = await _fileSystem.PickFolderAsync(_text.Get("editor_interop_pick-level-folder"));
            return !string.IsNullOrEmpty(folder) && TryRead(folder, input);
        }

        /// <summary> Fills the generator's input from a folder already chosen. </summary>
        public bool TryRead(string folder, IABLevelInput input)
        {
            if (input == null || string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return false;

            var levelPath = Path.Combine(folder, LevelFileName);
            if (!File.Exists(levelPath))
            {
                // A folder with no level document is the one case worth refusing outright: there is
                // nothing to import, and importing the metadata alone would produce an empty level
                // wearing somebody else's name.
                BHLogger.LogWarning<ABFolderService>($"No {LevelFileName} in '{folder}'.");
                return false;
            }

            input.SourceFolder = folder;
            input.LevelJson = ReadOrEmpty(levelPath);
            input.MetaJson = ReadOrEmpty(FindByExtension(folder, MetaExtension));
            var audio = FindAudio(folder);
            input.AudioFileName = FileNameOrEmpty(audio);
            input.AudioLengthSeconds = AudioDurationReader.TryReadSeconds(audio);
            return !string.IsNullOrEmpty(input.LevelJson);
        }

        /// <summary> Copies the song and the cover art into the level folder the import just
        /// created, and points the metadata at the cover. Called after the level exists, since that
        /// is when the folder does, and before it is saved, since it rewrites the metadata. </summary>
        public void CopyResources(string sourceFolder, LevelMeta meta)
        {
            if (meta == null || string.IsNullOrEmpty(sourceFolder) || !Directory.Exists(sourceFolder)) return;

            var target = PathUtils.GetLevelDirectoryInfo(meta.LevelId);
            target.Create();

            CopyIfPresent(FindAudio(sourceFolder), target.FullName);
            CopyLogo(sourceFolder, target.FullName, meta);
        }

        // Whatever the source folder called its cover, the level gets it under one of the two names
        // the format reserves - and which of them is decided by the file's OWN BYTES rather than by
        // the extension it arrived under (Core's LevelLogoFile, shared with the editor's own logo
        // picker). A source folder is a stranger's: the texture loader sniffs the bytes and plays
        // either way, but a .jpg written as a .png is a lie the next tool to open the folder has no
        // reason to expect.
        //
        // The REFERENCE is rewritten too, and that is the half that was missing: LevelMeta defaults
        // to logo.png while an Afterbeat cover is a .jpg, so the art landed on disk and then nothing
        // ever pointed at it. Nothing probes extensions - LevelLogoService.Reload loads exactly the
        // uri it is given.
        private static void CopyLogo(string sourceFolder, string targetFolder, LevelMeta meta)
        {
            var source = FindLogo(sourceFolder);
            if (string.IsNullOrEmpty(source)) return;

            var staged = Path.Combine(targetFolder, LevelLogoFile.StagingFileName);
            CopyIfPresent(source, staged);

            var fileName = LevelLogoFile.Place(new DirectoryInfo(targetFolder), staged);
            if (fileName == null) return;

            meta.LevelLogo = new ResourceKey(ResourceUriType.LevelPath, fileName);
        }

        #endregion

        #region Writing

        /// <summary> What an Afterbeat folder export amounted to: where it landed, and what the
        /// mapping had to say about it. <see cref="Folder"/> is null when nothing was written. </summary>
        public readonly struct ABWriteOutcome
        {
            /// <summary> The folder written to, or null when the author cancelled or it failed. </summary>
            public readonly string Folder;

            /// <summary> What crossed and what did not. Null when nothing was attempted. </summary>
            public readonly InteropReport Report;

            public ABWriteOutcome(string folder, InteropReport report)
            {
                Folder = folder;
                Report = report;
            }

            /// <summary> Whether anything landed on disk. </summary>
            public bool Written => !string.IsNullOrEmpty(Folder);
        }

        /// <summary> Opens a folder picker and writes the level into it. Returns the folder written
        /// to, or null when the author cancelled. </summary>
        public async UniTask<ABWriteOutcome> PickAndWriteAsync(Level level, LevelMeta meta)
        {
            if (!IsSupported) return default;

            var folder = await _fileSystem.PickFolderAsync(_text.Get("editor_interop_write-level-folder"));
            if (string.IsNullOrEmpty(folder)) return default;

            // An `out` parameter cannot cross an `await`, which is what turned this into a value:
            // the picker is asynchronous now, so the report has to travel back rather than out.
            return Write(folder, level, meta, out var report)
                ? new ABWriteOutcome(folder, report)
                : new ABWriteOutcome(null, report);
        }

        /// <summary> Writes both documents into an existing folder. The song is NOT copied - this
        /// format has no reference to it, so whichever file the author puts beside the level is the
        /// one it plays, and guessing which of several audio resources that should be would be
        /// guessing. </summary>
        public bool Write(string folder, Level level, LevelMeta meta, out InteropReport report)
        {
            var exported = ABInterop.ExportLevel(level, meta);
            report = exported.Report;

            if (string.IsNullOrEmpty(exported.LevelJson)) return false;

            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, LevelFileName), exported.LevelJson);
                if (!string.IsNullOrEmpty(exported.MetaJson))
                    File.WriteAllText(Path.Combine(folder, "metadata" + MetaExtension), exported.MetaJson);

                // Afterbeat reads the cover from beside the level document rather than out of the
                // metadata, so the file itself is the only way to carry one across, and it goes out
                // under the name that game looks for first. Its reader wants a .jpg, so a level
                // whose art is the .png this project prefers travels without one rather than with a
                // mislabelled file - reported by ABMetaExporter either way.
                CopyIfPresent(FindFirst(PathUtils.GetLevelDirectoryInfo(meta.LevelId).FullName,
                    FileNames.LogoFileNameJpg), Path.Combine(folder, CoverFileName));
                return true;
            }
            catch (IOException exception)
            {
                BHLogger.LogError<ABFolderService>($"Could not write to '{folder}': {exception.Message}");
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
                BHLogger.LogError<ABFolderService>($"Could not write '{fileName}': {exception.Message}");
                return false;
            }
        }

        /// <summary> Opens a file picker for one standalone Afterbeat document and hands back its
        /// text. Themes and prefabs are shared as single files there, outside any level folder. </summary>
        public async UniTask<string> PickAndReadDocumentAsync(string title, string extensionWithoutDot)
        {
            if (!IsSupported) return null;

            var path = await _fileSystem.OpenFileAsync(title, extensionWithoutDot);
            return string.IsNullOrEmpty(path) ? null : ReadOrEmpty(path);
        }

        /// <summary> Picks a folder to write standalone documents into. </summary>
        public async UniTask<string> PickFolderAsync(string title)
            => IsSupported ? await _fileSystem.PickFolderAsync(title) : null;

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
                BHLogger.LogWarning<ABFolderService>($"Could not read '{path}': {exception.Message}");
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
                BHLogger.LogWarning<ABFolderService>(
                    $"Could not copy '{sourcePath}': {exception.Message}");
            }
        }

        #endregion
    }
}