using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models;
using BH.SDK.Generators.External;
using BH.Core.Utils;
using BH.SDK.Interop;
using BH.SDK.Models;
using BH.SDK.Serialization;
using BH.SDK.Services.Content;
using BH.SDK.Services.Package;
using BH.Services.Shared.Storage;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services
{
    // The host half of the level package: everything the SDK's pipeline deliberately refuses to
    // decide. Which folder or file the author picked, which thread the compression runs on, and what
    // to do when it fails - the SDK owns the FORMAT and nothing else, which is what lets the same
    // three classes serve this editor and a server that has neither a dialog nor a main thread.
    //
    // THE PICKER RUNS ON THE MAIN THREAD AND THE WORK DOES NOT. A native dialog cannot be opened off
    // it, and packing a level with a 40 MB song through gzip is exactly the kind of pure managed
    // work that freezes a frame - the same split FileLoaderService already makes for serialization.
    // UniTask.RunOnThreadPool returns to the main thread on the way out, so the caller carries on
    // where it was.
    //
    // A cancelled dialog is not a failure and must not read as one: Cancelled is its own outcome,
    // separate from a report with issues in it.

    /// <summary> Exporting the open level as a package - folder or archive, protected or not. </summary>
    public class LevelPackageService
    {
        private readonly FileSystemService _fileSystem;
        private readonly SerializationService _serialization;

        public LevelPackageService(FileSystemService fileSystem, SerializationService serialization)
        {
            _fileSystem = fileSystem;
            _serialization = serialization;
        }

        // WHAT GATES AN EXPORT IS THE PICKER, NOT A REAL PATH. Everything below writes through
        // `IContentStore` and `Stream`, both of which `PickedLocationStores` supplies for a
        // `content://` location as readily as for a path - so Android needs only somewhere to put
        // the result, which is exactly what `CanSaveFile`/`CanPickFolder` answer.

        /// <summary> False where no native picker exists at all - iOS, WebGL. </summary>
        public bool IsSupported => _fileSystem.CanSaveFile && _fileSystem.CanPickFolder;

        /// <summary> Picks a destination and writes the level to it. </summary>
        public async UniTask<LevelExportOutcome> ExportAsync(Level level, LevelMetaInfo info,
            LevelExportMode mode, char[] passphrase, CancellationToken token = default)
        {
            if (level == null || info.IsNotValid()) return LevelExportOutcome.Cancelled();
            if (!IsSupported) return LevelExportOutcome.Cancelled();

            var destination = await PickAsync(mode, info);
            if (string.IsNullOrEmpty(destination)) return LevelExportOutcome.Cancelled();

            // The formats the level is ALREADY written in, not a fresh choice: an export is a copy
            // of this level, and a Blob level arriving as Json would be a conversion nobody asked
            // for. The Dangerous Zone's own dropdowns are where that decision is made.
            var options = new LevelPackageOptions
            {
                LevelFormat = info.LevelFormat,
                MetaFormat = info.MetaFormat,
            };

            try
            {
                return await UniTask.RunOnThreadPool(
                    () => WriteAsync(level, info, destination, mode, options, passphrase, token),
                    cancellationToken: token);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                BHLogger.LogError<LevelPackageService>($"Export to '{destination}' failed: {exception}");
                return LevelExportOutcome.Failed(destination, exception.Message);
            }
        }

        private async UniTask<LevelExportOutcome> WriteAsync(Level level, LevelMetaInfo info,
            string destination, LevelExportMode mode, LevelPackageOptions options, char[] passphrase,
            CancellationToken token)
        {
            var source = new DirectoryContentStore(info.LevelDirectory, "level");
            var plan = await LevelPackageBuilder.BuildAsync(level, info.Meta, source, token);

            var documentPassphrase = mode == LevelExportMode.FolderProtectedLevel ? passphrase : null;
            var archivePassphrase = mode == LevelExportMode.ArchiveProtected ? passphrase : null;

            if (mode.IsArchive())
            {
                using var file = PickedLocationStores.OpenWriteStream(destination);
                if (file == null)
                    throw new IOException($"Could not write to '{destination}'.");

                await LevelPackageWriter.WriteArchiveAsync(plan, source, file, _serialization, options,
                    archivePassphrase, token);
            }
            else
            {
                var target = PickedLocationStores.OpenFolderStore(destination, "package");
                if (target == null)
                    throw new IOException($"Could not open '{destination}' as a folder.");

                await LevelPackageWriter.WriteFolderAsync(plan, source, target, _serialization, options,
                    documentPassphrase, token);
            }

            return LevelExportOutcome.Written(destination, plan.Report, plan.DroppedFileCount);
        }

        // A ".tar.gz" is two extensions, and a save dialog filters on one - so the compound name is
        // built by offering "<level>.tar" and letting the dialog append the ".gz" it is filtering
        // for. The protected form gets the same treatment one layer out.
        private UniTask<string> PickAsync(LevelExportMode mode, LevelMetaInfo info)
        {
            var name = SuggestName(info);

            switch (mode)
            {
                case LevelExportMode.Archive:
                    return _fileSystem.SaveFileAsync("Export level package", name + ".tar", "gz");

                case LevelExportMode.ArchiveProtected:
                    return _fileSystem.SaveFileAsync("Export protected level package",
                        name + FileNames.PackageExtension, "gpg");

                default:
                    return _fileSystem.PickFolderAsync("Select a folder to export the level into");
            }
        }

        // The level's own id, not its name: a name is localized, may be empty, and may carry
        // anything a text field accepts, while the id is what the folder on disk is already called.
        // The author renames it in the dialog if they want something else.
        private static string SuggestName(LevelMetaInfo info) =>
            info.Meta?.LevelId.value.ToString() ?? FileNames.LevelFileBaseName;

        #region Import

        // WHAT A PACKAGE IS IS SNIFFED, NOT FILTERED BY EXTENSION - the picker offers the three
        // spellings an export writes, but the reader decides from the bytes. A file somebody renamed
        // still opens, and a .tar.gz that is really something else still refuses.
        private const string PackageExtensions = "gz,gpg,tar";

        /// <summary> Picks a package and fills the generator's input from it. The whole package is
        /// read in one pass, and its payload travels in the outcome: the files are needed again
        /// later, once the level this import creates actually has a folder to put them in. </summary>
        public async UniTask<LevelImportOutcome> PickAndReadAsync(ILevelPackageInput input,
            char[] passphrase, CancellationToken token = default)
        {
            if (input == null || !_fileSystem.CanPickFile) return LevelImportOutcome.Cancelled();

            var path = await _fileSystem.OpenFileAsync("Select a level package", PackageExtensions);
            if (string.IsNullOrEmpty(path)) return LevelImportOutcome.Cancelled();

            return await ReadAsync(input, path, passphrase, token);
        }

        /// <summary> Reads a package already chosen. Separate from the picker so that answering the
        /// passphrase prompt re-reads the same file - being asked to find it again is not a
        /// prompt. </summary>
        public async UniTask<LevelImportOutcome> ReadAsync(ILevelPackageInput input, string path,
            char[] passphrase, CancellationToken token = default)
        {
            if (input == null || string.IsNullOrEmpty(path)) return LevelImportOutcome.Cancelled();

            try
            {
                var content = await UniTask.RunOnThreadPool(() => OpenAsync(path, passphrase, token),
                    cancellationToken: token);

                if (!content.IsOk) return LevelImportOutcome.Refused(path, content.Result);

                input.LevelBytes = content.LevelBytes;
                input.LevelFormat = content.LevelFormat;
                input.MetaBytes = content.MetaBytes;
                input.MetaFormat = content.MetaFormat;
                input.SourcePath = path;
                input.ResourceFileNames = ToArray(content.ResourceFileNames);

                return LevelImportOutcome.Read(path, content);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                BHLogger.LogError<LevelPackageService>($"Reading '{path}' failed: {exception}");
                return LevelImportOutcome.Refused(path, LevelPackageOpenResult.NotAPackage);
            }
        }

        private static async UniTask<LevelPackageContent> OpenAsync(string path, char[] passphrase,
            CancellationToken token)
        {
            // A folder is a package too - it is exactly what the folder export writes - so a
            // location naming one is read as one rather than refused for not being an archive.
            if (PickedLocationStores.IsFolder(path))
            {
                var folder = PickedLocationStores.OpenFolderStore(path, "package");
                if (folder == null) return LevelPackageContent.Failed(LevelPackageOpenResult.NotAPackage);

                return await LevelPackageReader.ReadAsync(folder, passphrase, token);
            }

            // SEEKABLE is a hard requirement of the stream overload, and it is why a picked document
            // is staged into a real file rather than read through a content provider: those streams
            // are forward-only, and the reader sniffs the format before it types the payload.
            using var file = PickedLocationStores.OpenReadStream(path);
            if (file == null) return LevelPackageContent.Failed(LevelPackageOpenResult.NotAPackage);

            return await LevelPackageReader.ReadAsync(file, passphrase, token: token);
        }

        /// <summary> Copies the package's own files into the level the import just created. Called
        /// after the level exists, since that is when its folder does, and before it is saved, since
        /// the level references those files by name. </summary>
        public async UniTask CopyResourcesAsync(LevelImportOutcome outcome, LevelMeta meta,
            CancellationToken token = default)
        {
            if (meta == null || outcome.Payload == null) return;

            var target = PathUtils.GetLevelDirectoryInfo(meta.LevelId);
            target.Create();

            var store = new DirectoryContentStore(target, "level");
            var listing = await outcome.Payload.ListAsync(string.Empty, token);

            foreach (var path in listing)
            {
                token.ThrowIfCancellationRequested();
                // The two documents are written by the level's own save path, out of the model the
                // generator just built - copying the package's own copies over them would put the
                // pre-import ids back, and in the protected case would leave an encrypted
                // level.json.gpg beside a plain one.
                if (PathUtils.IsLevelDocument(path)) continue;

                using var source = await outcome.Payload.OpenReadAsync(path, token);
                using var destination = await store.OpenWriteAsync(path, token);
                await source.CopyToAsync(destination, 81920, token);
            }
        }

        private static string[] ToArray(IReadOnlyList<string> names)
        {
            if (names == null) return Array.Empty<string>();

            var array = new string[names.Count];
            for (var i = 0; i < names.Count; i++) array[i] = names[i];
            return array;
        }

        #endregion
    }

    /// <summary> What reading a package produced. </summary>
    public readonly struct LevelImportOutcome
    {
        public readonly bool WasCancelled;
        public readonly string SourcePath;
        public readonly LevelPackageOpenResult Result;
        public readonly IContentStore Payload;
        public readonly int FileCount;

        private LevelImportOutcome(bool cancelled, string sourcePath, LevelPackageOpenResult result,
            IContentStore payload, int fileCount)
        {
            WasCancelled = cancelled;
            SourcePath = sourcePath;
            Result = result;
            Payload = payload;
            FileCount = fileCount;
        }

        public bool Succeeded => !WasCancelled && Result == LevelPackageOpenResult.Ok;

        /// <summary> Whether the package is protected and nobody has typed a passphrase yet - the
        /// one refusal a host answers by asking rather than by reporting. </summary>
        public bool NeedsPassphrase => Result == LevelPackageOpenResult.PassphraseRequired;

        public static LevelImportOutcome Cancelled() =>
            new(true, null, LevelPackageOpenResult.Ok, null, 0);

        public static LevelImportOutcome Read(string sourcePath, LevelPackageContent content) =>
            new(false, sourcePath, content.Result, content.Payload, content.ResourceFileNames?.Count ?? 0);

        public static LevelImportOutcome Refused(string sourcePath, LevelPackageOpenResult result) =>
            new(false, sourcePath, result, null, 0);
    }

    /// <summary> What an export did. </summary>
    public readonly struct LevelExportOutcome
    {
        public readonly bool WasCancelled;
        public readonly string Destination;
        public readonly InteropReport Report;
        public readonly int DroppedFileCount;
        public readonly string Error;

        private LevelExportOutcome(bool cancelled, string destination, InteropReport report,
            int droppedFileCount, string error)
        {
            WasCancelled = cancelled;
            Destination = destination;
            Report = report;
            DroppedFileCount = droppedFileCount;
            Error = error;
        }

        public bool Succeeded => !WasCancelled && string.IsNullOrEmpty(Error);

        public static LevelExportOutcome Cancelled() =>
            new(true, null, null, 0, null);

        public static LevelExportOutcome Written(string destination, InteropReport report, int dropped) =>
            new(false, destination, report, dropped, null);

        public static LevelExportOutcome Failed(string destination, string error) =>
            new(false, destination, null, 0, error);
    }
}