using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Profile;
using BH.SDK.Models.Statistics;
using BH.SDK.Serialization;
using BH.SDK.Services.Content;
using BH.SDK.Services.Profile;
using BH.SDK.Versions;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Storage;
using BH.Shared.Logging;
using BH.Shared.Progress;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;

namespace BH.Services.Root.Services.ProfileTransfer
{
    // THE WHOLE PLAYER, IN ONE ZIP AND BACK. What it exists for is a device the game cannot follow a
    // player to on its own: a reinstall on Android wipes persistentDataPath, and an independent build
    // and a store build of the same game cannot even update each other (different signing keys) - so a
    // phone is the case this was built for, and a PC simply gets it for free.
    //
    // AN IMPORT NEVER WRITES INTO THE PROFILE UNTIL THE VERY END. It unpacks into profile-backups/
    // staging/, refuses the whole archive if any document in it is from a newer build (Rule 11 - a
    // newer file is refused, never degraded), builds the final trees there, writes the one backup of
    // what it is about to replace, and only then swaps by rename (ProfileSwap). A failure anywhere
    // before the swap leaves the profile exactly as it was; a failure during it is rolled back, now
    // or at the next boot.
    //
    // SETTINGS ARE NOT SWAPPED LIKE A FOLDER. The game holds them live in memory, sub-objects handed
    // out by reference, so they arrive the way GameSavesFlow writes them: PullSettings into the live
    // instance, then a save. A phone's controls and graphics on a desktop - or the reverse - are worse
    // than no settings at all, so those two groups stay local when the archive came from the other
    // platform class (decided with the author).
    //
    // IMPORT AND RESTORE ARE MENU-ONLY; EXPORT IS NOT. A running level or an open editor holds level
    // files and statistics open, and replacing them underneath would be undefined; exporting only
    // reads (and flushes statistics first, so the archive is current).
    //
    // Statistics and settings follow GameSavesService: while saves are suppressed nothing may write
    // them, so they cannot be imported; while newer files are on disk, memory holds defaults, so
    // exporting them would carry the wrong numbers. Levels and the library are never gated, the same
    // policy that service's own header states.

    /// <summary> Exports the player's profile to a zip, imports one by replace or merge, and keeps the
    /// one backup an import takes. </summary>
    public class ProfileTransferService : IDisposable
    {
        private const string ArchiveExtension = "zip";
        private const string ExportNamePrefix = "bullet-hero-profile-";
        private const string BackupNamePrefix = "bullet-hero-profile-backup-";
        private const string RestoreFileName = "restore.zip";
        private const string ExportFileName = "export.zip";
        private const string CollectionsPrefix = FileNames.CollectionsDirectory + "/";

        private readonly FileSystemService _fileSystem;
        private readonly BusyGateService _busy;
        private readonly LoadingScreenService _loading;
        private readonly StatisticsService _statistics;
        private readonly GameData _gameData;
        private readonly FileLoaderService _fileLoader;
        private readonly GameSavesService _saves;
        private readonly LevelsCache _levelsCache;
        private readonly LevelsExplorer _levelsExplorer;
        private readonly LevelProtectionService _protection;
        private readonly CollectionsService _collections;
        private readonly ThemeLibraryService _themes;
        private readonly EffectLibraryService _effects;
        private readonly ShapeLibraryService _shapes;
        private readonly PrefabLibraryService _prefabs;
        private readonly ScopeManager _scopes;

        private readonly Subject<ProfileTransferOutcome> _imported = new();
        private readonly Subject<Unit> _backupChanged = new();

        private ProfilePaths _paths;
        private ProfileBackupStore _backup;

        public ProfileTransferService(FileSystemService fileSystem, BusyGateService busy,
            LoadingScreenService loading, StatisticsService statistics, GameData gameData,
            FileLoaderService fileLoader, GameSavesService saves, LevelsCache levelsCache,
            LevelsExplorer levelsExplorer, LevelProtectionService protection, CollectionsService collections,
            ThemeLibraryService themes, EffectLibraryService effects, ShapeLibraryService shapes,
            PrefabLibraryService prefabs, ScopeManager scopes)
        {
            _fileSystem = fileSystem;
            _busy = busy;
            _loading = loading;
            _statistics = statistics;
            _gameData = gameData;
            _fileLoader = fileLoader;
            _saves = saves;
            _levelsCache = levelsCache;
            _levelsExplorer = levelsExplorer;
            _protection = protection;
            _collections = collections;
            _themes = themes;
            _effects = effects;
            _shapes = shapes;
            _prefabs = prefabs;
            _scopes = scopes;
        }

        /// <summary> Fires after an import or a restore changed the profile. </summary>
        public IObservable<ProfileTransferOutcome> Imported => _imported;

        /// <summary> Fires when the one backup was written, restored or deleted. </summary>
        public IObservable<Unit> BackupChanged => _backupChanged;

        /// <summary> False where no native picker exists - iOS, WebGL. </summary>
        public bool IsSupported => _fileSystem.CanSaveFile && _fileSystem.CanPickFile;

        /// <summary> Whether an import or a restore may run now - only from the main menu. </summary>
        public bool CanImportHere => _scopes.ActiveKey == _scopes.BootKey;

        /// <summary> The one backup, or null. </summary>
        public ProfileBackupInfo? BackupInfo => Backup.Info;

        /// <summary> The categories an export may carry right now. </summary>
        public ProfileCategory ExportableCategories =>
            _saves.HasNewerFiles
                ? ProfileCategory.All & ~(ProfileCategory.Settings | ProfileCategory.Statistics)
                : ProfileCategory.All;

        /// <summary> The categories an import of this archive may apply right now. </summary>
        public ProfileCategory ImportableCategories(ProfilePeek peek)
        {
            if (peek == null) return ProfileCategory.None;

            var categories = peek.Categories;
            if (_saves.Suppressed) categories &= ~(ProfileCategory.Settings | ProfileCategory.Statistics);
            return categories;
        }

        private ProfilePaths Paths => _paths ??= new ProfilePaths(Application.persistentDataPath);

        private ProfileBackupStore Backup => _backup ??= new ProfileBackupStore(Paths);

        public void Dispose()
        {
            _imported.Dispose();
            _backupChanged.Dispose();
        }

        #region Boot

        /// <summary> Finishes or undoes an import a dead process left half-swapped, and clears what an
        /// interrupted transfer left in staging. Call before settings.json is read. </summary>
        public void RecoverIfInterrupted()
        {
            var paths = Paths;

            try
            {
                if (ProfileSwap.RecoverIfInterrupted(paths.Staging))
                    BHLogger.LogWarning<ProfileTransferService>("Recovered a profile import interrupted mid-swap");

                DeleteDirectory(paths.Staging);
                Backup.DiscardPending();
            }
            catch (Exception exception)
            {
                BHLogger.LogError<ProfileTransferService>($"Profile recovery failed: {exception}");
            }
        }

        #endregion

        #region Export

        /// <summary> Picks a destination and writes the chosen categories to it. </summary>
        public async UniTask<ProfileTransferOutcome> ExportAsync(ProfileCategory categories,
            CancellationToken token = default)
        {
            categories &= ExportableCategories;
            if (categories == ProfileCategory.None || !IsSupported)
                return ProfileTransferOutcome.Of(ProfileTransferResult.Cancelled);

            var location = await _fileSystem.SaveFileAsync(string.Empty, ExportNamePrefix + DateStamp(),
                ArchiveExtension);
            if (string.IsNullOrEmpty(location)) return ProfileTransferOutcome.Of(ProfileTransferResult.Cancelled);

            if (!_busy.TryEnter(out var slot)) return ProfileTransferOutcome.Of(ProfileTransferResult.Busy);
            using var _ = slot;

            // CANCELLABLE WHILE PACKING, AND ONLY THEN. The archive is packed into staging and copied
            // to the picked location once whole, so a cancel never leaves half a zip where the player
            // asked for one - on Android a write stream commits to the picked document when it is
            // disposed, failed or not. The copy out is quick and is not offered as cancellable.
            using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
            using var session = _loading.Begin(LoadingStage.Exporting, cancel.Cancel);

            await _statistics.FlushAsync();

            var paths = Paths;
            var packed = Path.Combine(paths.Staging, ExportFileName);
            var manifest = NewManifest(categories);
            var settings = (categories & ProfileCategory.Settings) != 0 ? SerializeSettings() : null;
            var progress = NewProgress(await UniTask.RunOnThreadPool(() => MeasureLive(paths, categories),
                cancellationToken: token));

            try
            {
                var written = await UniTask.RunOnThreadPool(async () =>
                {
                    var serialization = new SerializationService();
                    manifest.Levels.AddRange(ProfileLocalIndex.Scan(paths.LiveOf(ProfileCategory.Levels), serialization));

                    Directory.CreateDirectory(paths.Staging);
                    ProfileArchiveWriter.Outcome outcome;
                    using (var stream = new FileStream(packed, FileMode.Create, FileAccess.Write, FileShare.None, 81920))
                        outcome = await ProfileArchiveWriter.PackAsync(manifest, LiveStores(paths, categories), settings,
                            serialization, stream, progress, cancel.Token);

                    cancel.Token.ThrowIfCancellationRequested();

                    using (var source = new FileStream(packed, FileMode.Open, FileAccess.Read, FileShare.Read, 81920))
                    using (var destination = PickedLocationStores.OpenWriteStream(location)
                                             ?? throw new IOException($"Could not write to '{location}'."))
                        source.CopyTo(destination, 81920);

                    return outcome;
                }, cancellationToken: cancel.Token);

                BHLogger.Log<ProfileTransferService>($"Profile exported: {written.Files} files, {written.Bytes} bytes");
                return ProfileTransferOutcome.Written(written.Files, written.Bytes);
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested && !token.IsCancellationRequested)
            {
                BHLogger.Log<ProfileTransferService>("Profile export cancelled");
                return ProfileTransferOutcome.Of(ProfileTransferResult.Cancelled);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                BHLogger.LogError<ProfileTransferService>($"Profile export to '{location}' failed: {exception}");
                return ProfileTransferOutcome.Of(ProfileTransferResult.Failed);
            }
            finally
            {
                await UniTask.RunOnThreadPool(() => DeleteDirectory(paths.Staging));
            }
        }

        #endregion

        #region Import

        /// <summary> Picks an archive and reads its directory and manifest. Null when the player
        /// cancelled; a session whose peek is not Ok when the archive is refused. </summary>
        public async UniTask<ProfileImportSession> PickImportAsync(CancellationToken token = default)
        {
            if (!IsSupported) return null;

            var location = await _fileSystem.OpenFileAsync(string.Empty, ArchiveExtension);
            if (string.IsNullOrEmpty(location)) return null;

            Stream stream = null;
            try
            {
                // On Android a picked document opens as a seekable staged copy, which is what the
                // reader needs: a zip is read from its directory at the end.
                stream = await UniTask.RunOnThreadPool(() => PickedLocationStores.OpenReadStream(location),
                    cancellationToken: token);
                if (stream == null) throw new IOException($"Could not open '{location}'.");

                // AsUniTask(false): the default continues on the CURRENT SynchronizationContext, and
                // a pool thread has none - "The current SynchronizationContext may not be used as a
                // TaskScheduler" was the whole of why import never reached its window.
                var opened = stream;
                var peek = await UniTask.RunOnThreadPool(
                    () => ProfileArchiveReader.PeekAsync(opened, new SerializationService(), token).AsUniTask(false),
                    cancellationToken: token);

                return new ProfileImportSession(stream, peek, isBackup: false);
            }
            catch (OperationCanceledException)
            {
                stream?.Dispose();
                throw;
            }
            catch (Exception exception)
            {
                stream?.Dispose();
                BHLogger.LogError<ProfileTransferService>($"Could not read '{location}' as a profile: {exception}");
                return ProfileImportSession.Failed;
            }
        }

        /// <summary> Applies a peeked archive. <paramref name="confirm"/> is asked once the import is
        /// planned and before anything is written; answering false changes nothing. </summary>
        public async UniTask<ProfileTransferOutcome> ImportAsync(ProfileImportSession session,
            ProfileTransferChoice choice, Func<ProfileMergeSummary, UniTask<bool>> confirm,
            CancellationToken token = default)
        {
            if (session == null || choice == null || session.Peek == null)
                return ProfileTransferOutcome.Of(ProfileTransferResult.Cancelled);
            if (session.Peek.Result != ProfileReadResult.Ok)
                return ProfileTransferOutcome.Refused(session.Peek.Result, session.Peek.Manifest?.GameVersion);
            if (!CanImportHere) return ProfileTransferOutcome.Of(ProfileTransferResult.Cancelled);

            var categories = choice.Categories & ImportableCategories(session.Peek);
            if (categories == ProfileCategory.None) return ProfileTransferOutcome.Of(ProfileTransferResult.Cancelled);

            // Every picker BEFORE the busy slot: a dialog the player leaves open must not hold the one
            // slot every other write in the game waits on.
            string backupLocation = null;
            if (choice.SaveBackupToFolder)
            {
                backupLocation = await _fileSystem.SaveFileAsync(string.Empty, BackupNamePrefix + DateStamp(),
                    ArchiveExtension);
                if (string.IsNullOrEmpty(backupLocation))
                    return ProfileTransferOutcome.Of(ProfileTransferResult.Cancelled);
            }

            if (!_busy.TryEnter(out var slot)) return ProfileTransferOutcome.Of(ProfileTransferResult.Busy);
            using var _ = slot;

            return await ImportCoreAsync(session, categories, choice.Mode, backupLocation, confirm, token);
        }

        /// <summary> Restores the one backup over the categories it carries. What it replaces becomes
        /// the new backup, so a restore can itself be undone. </summary>
        public async UniTask<ProfileTransferOutcome> RestoreBackupAsync(CancellationToken token = default)
        {
            if (!CanImportHere || !Backup.Exists) return ProfileTransferOutcome.Of(ProfileTransferResult.Cancelled);
            if (!_busy.TryEnter(out var slot)) return ProfileTransferOutcome.Of(ProfileTransferResult.Busy);
            using var _ = slot;

            // Moved out of the way first: the import writes a NEW backup of what it replaces, and that
            // must not overwrite the very file being read. Put back if anything fails.
            var paths = Paths;
            var restoreFile = Path.Combine(paths.Backups, RestoreFileName);
            if (File.Exists(restoreFile)) File.Delete(restoreFile);
            File.Move(paths.BackupFile, restoreFile);

            var restored = false;
            try
            {
                using var stream = new FileStream(restoreFile, FileMode.Open, FileAccess.Read, FileShare.Read, 81920);
                var peek = await UniTask.RunOnThreadPool(
                    () => ProfileArchiveReader.PeekAsync(stream, new SerializationService(), token).AsUniTask(false),
                    cancellationToken: token);

                using var session = new ProfileImportSession(stream, peek, isBackup: true);
                if (peek.Result != ProfileReadResult.Ok)
                    return ProfileTransferOutcome.Refused(peek.Result, peek.Manifest?.GameVersion);

                var outcome = await ImportCoreAsync(session, ImportableCategories(peek), ProfileImportMode.Replace,
                    null, null, token);
                restored = outcome.Result == ProfileTransferResult.Done;
                return outcome;
            }
            finally
            {
                if (restored)
                {
                    TryDeleteFile(restoreFile);
                }
                else if (File.Exists(restoreFile))
                {
                    TryDeleteFile(paths.BackupFile);
                    File.Move(restoreFile, paths.BackupFile);
                }

                _backupChanged.OnNext(Unit.Default);
            }
        }

        private async UniTask<ProfileTransferOutcome> ImportCoreAsync(ProfileImportSession session,
            ProfileCategory categories, ProfileImportMode mode, string backupLocation,
            Func<ProfileMergeSummary, UniTask<bool>> confirm, CancellationToken token)
        {
            // TWO LOADING SESSIONS, NOT ONE: the loading screen is drawn above every modal, so the merge
            // question has to be asked between them or it would open underneath the screen that covers it.
            var loading = _loading.Begin(LoadingStage.Importing);

            // The backup and a merge both read the live statistics files, so they must be current.
            await _statistics.FlushAsync();

            var paths = Paths;
            var peek = session.Peek;
            var serialization = new SerializationService();
            var backupManifest = NewManifest(categories);
            var currentSettings = (categories & ProfileCategory.Settings) != 0 ? SerializeSettings() : null;

            try
            {
                await UniTask.RunOnThreadPool(async () =>
                {
                    DeleteDirectory(paths.Staging);
                    Directory.CreateDirectory(paths.Unpacked);

                    session.Stream.Position = 0;
                    await ProfileArchiveReader.UnpackAsync(session.Stream, new DirectoryContentStore(paths.Unpacked),
                        categories, peek, token);
                }, cancellationToken: token);

                var validation = await UniTask.RunOnThreadPool(() => Validate(paths, categories, serialization),
                    cancellationToken: token);
                if (validation.Result != ProfileReadResult.Ok)
                    return ProfileTransferOutcome.Refused(validation.Result, peek.Manifest?.GameVersion);
                if (validation.Settings == null) categories &= ~ProfileCategory.Settings;

                var plan = await UniTask.RunOnThreadPool(
                    () => Plan(paths, categories, mode, peek.Manifest, serialization), cancellationToken: token);

                // EVERY IMPORT ASKS once it is planned, Replace as much as Merge (decided with the author):
                // both overwrite the player's files, and the window is the last moment nothing has.
                if (confirm != null)
                {
                    loading.Dispose();
                    var confirmed = await confirm(plan.Summary);
                    loading = _loading.Begin(LoadingStage.Importing);

                    if (!confirmed) return ProfileTransferOutcome.Of(ProfileTransferResult.Cancelled);
                }

                using (_statistics.SuspendWrites())
                {
                    await UniTask.RunOnThreadPool(async () =>
                    {
                        backupManifest.Levels.AddRange(
                            ProfileLocalIndex.Scan(paths.LiveOf(ProfileCategory.Levels), serialization));
                        await WriteBackupAsync(paths, backupManifest, currentSettings, serialization, token);
                        if (backupLocation != null) CopyBackupTo(backupLocation);

                        ProfileSwap.Apply(plan.Moves, paths.Staging);
                        RestoreTimestamps(plan.Timestamps);
                    }, cancellationToken: token);

                    _backupChanged.OnNext(Unit.Default);

                    // Inside the suspension on purpose: the reload starts by dropping every dirty mark,
                    // so no flush can land between the swap and the moment the cache forgets the old
                    // numbers.
                    if ((categories & ProfileCategory.Statistics) != 0)
                        await _statistics.ReloadAfterImportAsync();
                }

                if (validation.Settings != null) await ApplySettingsAsync(validation.Settings, peek.Manifest);

                if ((categories & ProfileCategory.Levels) != 0)
                {
                    _protection.Clear();
                    _levelsCache.Clear();
                    await _levelsExplorer.Fetch(token);
                }

                if ((categories & ProfileCategory.Library) != 0)
                {
                    await _collections.Fetch(token);
                    await UniTask.WhenAll(_themes.Fetch(token), _effects.Fetch(token), _shapes.Fetch(token),
                        _prefabs.Fetch(token));
                }

                var outcome = ProfileTransferOutcome.Imported(plan.Moves.Count,
                    mode == ProfileImportMode.Merge ? plan.Summary : null);
                BHLogger.Log<ProfileTransferService>(
                    $"Profile imported ({mode}, {categories}): {plan.Moves.Count} paths replaced");
                _imported.OnNext(outcome);
                return outcome;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                BHLogger.LogError<ProfileTransferService>($"Profile import failed, profile left as it was: {exception}");
                return ProfileTransferOutcome.Of(ProfileTransferResult.Failed);
            }
            finally
            {
                await UniTask.RunOnThreadPool(() =>
                {
                    DeleteDirectory(paths.Staging);
                    Backup.DiscardPending();
                });

                loading.Dispose();
            }
        }

        #endregion

        #region Backup

        /// <summary> Picks a destination and copies the one backup to it. </summary>
        public async UniTask<ProfileTransferOutcome> SaveBackupAsAsync(CancellationToken token = default)
        {
            if (!Backup.Exists || !IsSupported) return ProfileTransferOutcome.Of(ProfileTransferResult.Cancelled);

            var location = await _fileSystem.SaveFileAsync(string.Empty, BackupNamePrefix + DateStamp(),
                ArchiveExtension);
            if (string.IsNullOrEmpty(location)) return ProfileTransferOutcome.Of(ProfileTransferResult.Cancelled);

            if (!_busy.TryEnter(out var slot)) return ProfileTransferOutcome.Of(ProfileTransferResult.Busy);
            using var _ = slot;

            try
            {
                await UniTask.RunOnThreadPool(() => CopyBackupTo(location), cancellationToken: token);
                return ProfileTransferOutcome.Of(ProfileTransferResult.Done);
            }
            catch (Exception exception) when (!(exception is OperationCanceledException))
            {
                BHLogger.LogError<ProfileTransferService>($"Could not save the backup to '{location}': {exception}");
                return ProfileTransferOutcome.Of(ProfileTransferResult.Failed);
            }
        }

        /// <summary> How much <c>profile-backups/</c> holds on disk: the backup and anything an
        /// interrupted transfer left behind. </summary>
        public long CacheBytes
        {
            get
            {
                var directory = new DirectoryInfo(Paths.Backups);
                if (!directory.Exists) return 0;

                var total = 0L;
                foreach (var file in directory.GetFiles("*", SearchOption.AllDirectories)) total += file.Length;
                return total;
            }
        }

        // THE WHOLE FOLDER, not just the backup: profile-backups/ is the one place this feature writes,
        // so emptying it is the complete answer to "take back the space profile transfers used". A
        // journal of a half-done swap cannot be lost this way - RecoverIfInterrupted consumes it at
        // boot, before any screen exists - and the busy slot keeps it from running under an import.

        /// <summary> Deletes <c>profile-backups/</c> whole. Returns the bytes freed, or -1 when another
        /// write holds the busy slot or the delete failed. </summary>
        public long ClearCache()
        {
            if (!_busy.TryEnter(out var slot)) return -1;
            using var _ = slot;

            try
            {
                var bytes = CacheBytes;
                DeleteDirectory(Paths.Backups);
                _backupChanged.OnNext(Unit.Default);
                BHLogger.Log<ProfileTransferService>($"Profile cache cleared: {bytes} bytes");
                return bytes;
            }
            catch (Exception exception)
            {
                BHLogger.LogError<ProfileTransferService>($"Could not clear the profile cache: {exception}");
                return -1;
            }
        }

        /// <summary> Deletes the one backup. </summary>
        public bool DeleteBackup()
        {
            if (!_busy.TryEnter(out var slot)) return false;
            using var _ = slot;

            try
            {
                Backup.Delete();
                _backupChanged.OnNext(Unit.Default);
                return true;
            }
            catch (Exception exception)
            {
                BHLogger.LogError<ProfileTransferService>($"Could not delete the profile backup: {exception}");
                return false;
            }
        }

        private async UniTask WriteBackupAsync(ProfilePaths paths, ProfileManifest manifest, byte[] settings,
            SerializationService serialization, CancellationToken token)
        {
            try
            {
                using (var stream = Backup.OpenPending())
                    await ProfileArchiveWriter.PackAsync(manifest, LiveStores(paths, manifest.Categories), settings,
                        serialization, stream, null, token);

                Backup.Commit();
            }
            catch
            {
                Backup.DiscardPending();
                throw;
            }
        }

        private void CopyBackupTo(string location)
        {
            using var source = Backup.OpenRead();
            using var destination = PickedLocationStores.OpenWriteStream(location)
                                    ?? throw new IOException($"Could not write to '{location}'.");
            source.CopyTo(destination, 81920);
        }

        #endregion

        #region Validate and plan

        private readonly struct Validation
        {
            public Validation(ProfileReadResult result, UserSettings settings)
            {
                Result = result;
                Settings = settings;
            }

            public ProfileReadResult Result { get; }
            public UserSettings Settings { get; }
        }

        // EVERY DOCUMENT THE GAME WILL READ BACK IS READ HERE FIRST, so a newer one refuses the archive
        // whole before anything is replaced - not the first time the menu opens the level. The library
        // is not read: its readers already skip a newer file and say so, which is the documented
        // behaviour for a collection and costs the player nothing else.
        private static Validation Validate(ProfilePaths paths, ProfileCategory categories,
            SerializationService serialization)
        {
            UserSettings settings = null;

            try
            {
                var settingsPath = paths.UnpackedOf(ProfileCategory.Settings);
                if ((categories & ProfileCategory.Settings) != 0 && File.Exists(settingsPath))
                {
                    settings = serialization.DeserializeData<UserSettings>(File.ReadAllText(settingsPath));
                    if (settings == null) return new Validation(ProfileReadResult.Damaged, null);
                }

                var stats = paths.UnpackedOf(ProfileCategory.Statistics);
                if ((categories & ProfileCategory.Statistics) != 0 && Directory.Exists(stats))
                    foreach (var file in Directory.GetFiles(stats))
                    {
                        var text = File.ReadAllText(file);
                        object read = IsGlobalStatistics(file)
                            ? serialization.DeserializeData<GameStatistics>(text)
                            : serialization.DeserializeData<LevelStatistics>(text);
                        if (read == null) return new Validation(ProfileReadResult.Damaged, null);
                    }

                var levels = paths.UnpackedOf(ProfileCategory.Levels);
                if ((categories & ProfileCategory.Levels) != 0 && Directory.Exists(levels))
                    foreach (var folder in new DirectoryInfo(levels).GetDirectories())
                    {
                        var file = PathUtils.FindDataFile(folder, FileNames.MetadataFileBaseName);
                        if (file == null) continue;

                        var meta = serialization.DeserializeEnvelope<LevelMeta>(
                            File.ReadAllBytes(file.Value.File.FullName), file.Value.Format);
                        if (meta != null && meta.MinGeneration > LevelGenerations.Required())
                            return new Validation(ProfileReadResult.NewerGeneration, null);
                    }
            }
            catch (NewerGenerationException)
            {
                return new Validation(ProfileReadResult.NewerGeneration, null);
            }
            catch (Exception exception) when (!(exception is IOException))
            {
                BHLogger.LogWarning<ProfileTransferService>($"A document in the profile cannot be read: {exception.Message}");
                return new Validation(ProfileReadResult.Damaged, null);
            }

            return new Validation(ProfileReadResult.Ok, settings);
        }

        private sealed class ApplyPlan
        {
            public List<ProfileMove> Moves { get; } = new();
            public List<KeyValuePair<string, DateTime>> Timestamps { get; } = new();
            public ProfileMergeSummary Summary { get; } = new();
        }

        private static ApplyPlan Plan(ProfilePaths paths, ProfileCategory categories, ProfileImportMode mode,
            ProfileManifest manifest, SerializationService serialization)
        {
            var plan = new ApplyPlan();
            plan.Summary.Settings = (categories & ProfileCategory.Settings) != 0;

            foreach (var category in ProfileLayout.PackOrder)
            {
                if ((categories & category) == 0 || ProfileLayout.IsFile(category)) continue;

                var live = paths.LiveOf(category);
                var unpacked = paths.UnpackedOf(category);

                if (mode == ProfileImportMode.Replace)
                {
                    // "Exported and empty" is an instruction too: the category is emptied.
                    Directory.CreateDirectory(unpacked);
                    plan.Moves.Add(new ProfileMove(live, unpacked));

                    if (category == ProfileCategory.Levels)
                        foreach (var level in manifest.Levels)
                            if (Directory.Exists(Path.Combine(unpacked, level.Folder)))
                                plan.Timestamps.Add(new KeyValuePair<string, DateTime>(
                                    Path.Combine(live, level.Folder), level.ModifiedUtc));
                    continue;
                }

                switch (category)
                {
                    case ProfileCategory.Levels:
                        PlanLevelMerge(plan, live, unpacked, manifest, serialization);
                        break;
                    case ProfileCategory.Statistics:
                        PlanStatisticsMerge(plan, live, unpacked, Path.Combine(paths.Merged, ProfileLayout.RootOf(category)),
                            serialization);
                        break;
                    default:
                        PlanAddMissing(plan, category, live, unpacked);
                        break;
                }
            }

            return plan;
        }

        private static void PlanLevelMerge(ApplyPlan plan, string live, string unpacked, ProfileManifest manifest,
            SerializationService serialization)
        {
            var incoming = new List<ProfileLevelEntry>();
            foreach (var level in manifest.Levels)
                if (Directory.Exists(Path.Combine(unpacked, level.Folder)))
                    incoming.Add(level);

            var levels = ProfileMergePlanner.PlanLevels(incoming, ProfileLocalIndex.Scan(live, serialization));

            foreach (var move in levels.Added) Place(plan, live, unpacked, move);
            foreach (var move in levels.Replaced) Place(plan, live, unpacked, move);

            plan.Summary.LevelsAdded = levels.Added.Count;
            plan.Summary.LevelsReplaced = levels.Replaced.Count;
            plan.Summary.LevelsKept = levels.KeptLocal.Count;
        }

        private static void Place(ApplyPlan plan, string live, string unpacked, ProfileLevelMove move)
        {
            var target = Path.Combine(live, move.TargetFolder);
            plan.Moves.Add(new ProfileMove(target, Path.Combine(unpacked, move.Incoming.Folder)));
            plan.Timestamps.Add(new KeyValuePair<string, DateTime>(target, move.Incoming.ModifiedUtc));
        }

        // Built whole in staging - the local files copied in, the incoming ones merged over them - and
        // swapped in as one folder, so stats/ is never half old and half new.
        private static void PlanStatisticsMerge(ApplyPlan plan, string live, string unpacked, string merged,
            SerializationService serialization)
        {
            if (!Directory.Exists(unpacked)) return;

            Directory.CreateDirectory(merged);
            if (Directory.Exists(live))
                foreach (var file in Directory.GetFiles(live))
                    File.Copy(file, Path.Combine(merged, Path.GetFileName(file)));

            string incomingGlobal = null;

            foreach (var file in Directory.GetFiles(unpacked))
            {
                if (IsGlobalStatistics(file))
                {
                    incomingGlobal = file;
                    continue;
                }

                var target = Path.Combine(merged, Path.GetFileName(file));
                if (!File.Exists(target))
                {
                    File.Copy(file, target);
                    continue;
                }

                var local = TryRead<LevelStatistics>(target, serialization);
                if (local == null)
                {
                    // A local file this build cannot read is kept as it is, never overwritten.
                    continue;
                }

                StatisticsMerge.Merge(local, serialization.DeserializeData<LevelStatistics>(File.ReadAllText(file)));
                File.WriteAllText(target, serialization.SerializeData(local));
            }

            var globalTarget = Path.Combine(merged, FileNames.StatisticsFileName);
            if (incomingGlobal != null)
            {
                var levels = new List<LevelStatistics>();
                foreach (var file in Directory.GetFiles(merged))
                {
                    if (IsGlobalStatistics(file)) continue;
                    var level = TryRead<LevelStatistics>(file, serialization);
                    if (level != null) levels.Add(level);
                }

                var global = File.Exists(globalTarget)
                    ? TryRead<GameStatistics>(globalTarget, serialization)
                    : new GameStatistics();

                if (global != null)
                {
                    StatisticsMerge.Merge(global,
                        serialization.DeserializeData<GameStatistics>(File.ReadAllText(incomingGlobal)), levels);
                    File.WriteAllText(globalTarget, serialization.SerializeData(global));
                }
            }

            plan.Moves.Add(new ProfileMove(live, merged));
            plan.Summary.Statistics = true;
        }

        // ADD WHAT IS MISSING, KEEP WHAT IS THERE - nothing in the library, an autosave or a report has a
        // timestamp a merge could compare, so a path the profile already holds stays as it is (decided
        // with the author). A COLLECTION is one unit, never mixed file by file: half of one collection
        // and half of another under one guid would be a collection neither side ever had.
        private static void PlanAddMissing(ApplyPlan plan, ProfileCategory category, string live, string unpacked)
        {
            if (!Directory.Exists(unpacked)) return;

            var collections = new HashSet<string>(StringComparer.Ordinal);

            foreach (var file in Directory.GetFiles(unpacked, "*", SearchOption.AllDirectories))
            {
                var relative = file.Substring(unpacked.Length + 1).Replace('\\', '/');

                if (category == ProfileCategory.Library && relative.StartsWith(CollectionsPrefix, StringComparison.Ordinal))
                {
                    var end = relative.IndexOf('/', CollectionsPrefix.Length);
                    if (end < 0) continue;

                    var unit = relative.Substring(0, end);
                    if (!collections.Add(unit)) continue;

                    AddUnit(plan, Path.Combine(live, unit), Path.Combine(unpacked, unit));
                    continue;
                }

                AddUnit(plan, Path.Combine(live, relative), file);
            }
        }

        private static void AddUnit(ApplyPlan plan, string live, string incoming)
        {
            if (File.Exists(live) || Directory.Exists(live))
            {
                plan.Summary.FilesKept++;
                return;
            }

            plan.Moves.Add(new ProfileMove(live, incoming));
            plan.Summary.FilesAdded++;
        }

        // The archive could not carry them, so the manifest did: every placed level's document gets
        // back the time it had on the exporting device.
        private static void RestoreTimestamps(List<KeyValuePair<string, DateTime>> timestamps)
        {
            foreach (var pair in timestamps)
            {
                if (pair.Value == default) continue;

                var folder = new DirectoryInfo(pair.Key);
                var file = PathUtils.FindDataFile(folder, FileNames.LevelFileBaseName)
                           ?? PathUtils.FindProtectedDataFile(folder, FileNames.LevelFileBaseName);
                if (file == null) continue;

                try
                {
                    File.SetLastWriteTimeUtc(file.Value.File.FullName, pair.Value);
                }
                catch (IOException)
                {
                }
            }
        }

        #endregion

        #region Settings

        private byte[] SerializeSettings() =>
            Encoding.UTF8.GetBytes(new SerializationService().SerializeData(_gameData.Settings));

        private async UniTask ApplySettingsAsync(UserSettings imported, ProfileManifest manifest)
        {
            if (IsMobile(manifest.Platform) != Application.isMobilePlatform)
            {
                imported.Controls = _gameData.Settings.Controls.Copy();
                imported.Graphics = _gameData.Settings.Graphics.Copy();
            }

            _gameData.PullSettings(imported);
            await _fileLoader.Save(BasePathType.PersistentData, FileNames.SettingsFileName, _gameData.Settings);
        }

        private static bool IsMobile(string platform) =>
            Enum.TryParse(platform, out RuntimePlatform parsed) &&
            (parsed == RuntimePlatform.Android || parsed == RuntimePlatform.IPhonePlayer);

        #endregion

        #region Helpers

        private static ProfileManifest NewManifest(ProfileCategory categories) => new()
        {
            CreatedUtc = DateTime.UtcNow,
            GameVersion = Application.version,
            ModelGeneration = ModelGenerations.Current,
            Platform = Application.platform.ToString(),
            Categories = categories,
        };

        private static Dictionary<ProfileCategory, IContentStore> LiveStores(ProfilePaths paths, ProfileCategory categories)
        {
            var stores = new Dictionary<ProfileCategory, IContentStore>();

            foreach (var category in ProfileLayout.PackOrder)
            {
                if ((categories & category) == 0 || ProfileLayout.IsFile(category)) continue;

                var live = paths.LiveOf(category);
                if (Directory.Exists(live)) stores[category] = new DirectoryContentStore(live, ProfileLayout.RootOf(category));
            }

            return stores;
        }

        private static long MeasureLive(ProfilePaths paths, ProfileCategory categories)
        {
            var total = 0L;

            foreach (var category in ProfileLayout.PackOrder)
            {
                if ((categories & category) == 0 || ProfileLayout.IsFile(category)) continue;

                var live = paths.LiveOf(category);
                if (!Directory.Exists(live)) continue;

                foreach (var file in new DirectoryInfo(live).GetFiles("*", SearchOption.AllDirectories))
                {
                    var relative = Path.GetRelativePath(live, file.FullName).Replace(Path.DirectorySeparatorChar, '/');
                    if (!ProfileLayout.IsTransient(category, relative)) total += file.Length;
                }
            }

            return total;
        }

        // Built on the main thread, so its callbacks are posted back to it - the loading screen is UI.
        private IProgress<long> NewProgress(long total)
        {
            if (total <= 0) return null;

            var done = 0L;
            return new Progress<long>(bytes =>
            {
                done += bytes;
                _loading.ReportProgress((float)((double)done / total));
            });
        }

        private static bool IsGlobalStatistics(string path) =>
            string.Equals(Path.GetFileName(path), FileNames.StatisticsFileName, StringComparison.Ordinal);

        private static T TryRead<T>(string path, SerializationService serialization) where T : class
        {
            try
            {
                return serialization.DeserializeData<T>(File.ReadAllText(path));
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string DateStamp() => DateTime.Now.ToString("yyyy-MM-dd");

        private static void DeleteDirectory(string path)
        {
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (IOException)
            {
            }
        }

        #endregion
    }
}
