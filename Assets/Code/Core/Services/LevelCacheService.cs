using System;
using System.IO;
using System.Threading;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization;
using BH.SDK.Services.Cache;
using BH.SDK.Services.Content;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;

namespace BH.Core.Services
{
    // =========================================================================================
    // DEAD CODE, KEPT ON PURPOSE - A DELETION CANDIDATE.
    //
    // Nothing constructs, registers or calls this. The level cache is disconnected from the game:
    // `RootScope` does not register `LevelCacheService`, and `LevelLoaderService` no longer hooks
    // it on any read, write or delete. It is left in the tree for ONE reason - the session that
    // builds the `.blob` format is meant to read it before deleting it, because it is a worked
    // example of what a hand-written codec for this model looks like and which of its types are
    // polymorphic. See docs/issues/ROSLYN_PLAN.md, and LOADING_HISTORY.md section 10.
    //
    // WHY IT IS GOING RATHER THAN BEING FIXED: everything here is what a fast FORMAT does, plus
    // the cost of deciding when it is stale, an invalidation hook on every write path, and a
    // second hand-written serializer to keep in step with the real one. A format has none of
    // those problems, because it cannot disagree with the file - it IS the file.
    //
    // DO NOT WIRE IT BACK UP to make something faster. If loading is slow, that is the format's
    // job now.
    // =========================================================================================

    // THE HOST'S HALF OF THE LEVEL POOL, and the split is the SDK's usual one: the pool decides
    // what a cached level IS and when it stops answering (`LevelCachePool`, `LevelCacheKey`), this
    // decides where the blobs live and what a level's identity is on THIS device. The library never
    // learns about `Application.persistentDataPath`, and this never learns about the payload.
    //
    // A LEVEL IS IDENTIFIED BY ITS FOLDER, not by its LevelId, and that is deliberate even though
    // the folder is usually named by the id. A level can be opened from anywhere - an import, a
    // package unpacked to a temporary directory, a folder a player dropped in - and two of those can
    // legitimately carry the same id while being different documents on disk. The folder is what the
    // read actually happened against, so it is what the cache answers for.
    //
    // A PROTECTED LEVEL IS NEVER CACHED. Its whole point is that its content is not readable on
    // disk without the passphrase, and a payload holding the decrypted objects beside it would give
    // that away completely - the same defect the backup path still has and which is recorded in
    // docs/issues/AUTOSAVE_HISTORY.md. There is no setting for this and there should not be one.
    //
    // EVERY FAILURE HERE IS A MISS. No exception leaves this class on the read path: a store that
    // cannot be created, a level file that vanished between two calls, a payload from another
    // build - all of them mean the level is parsed the ordinary way, which is what it did before
    // this existed.

    /// <summary> Keeps parsed levels on this device so a second load of one costs a decode rather
    /// than a parse. </summary>
    public class LevelCacheService
    {
        private readonly LevelCachePool _pool;

        /// <summary> Whether anything survives to the next session. False when the cache directory
        /// could not be created, which is a device problem rather than a level problem. </summary>
        public bool Persistent => _pool != null && _pool.HasStore;

        public LevelCacheService(SerializationService serialization)
        {
            if (serialization == null) throw new ArgumentNullException(nameof(serialization));

            _pool = new LevelCachePool(serialization, CreateStore());
        }

        // Built once, and a failure is reported once: a device with no writable location still gets
        // the memory tier, which is most of the value inside one session.
        private static IContentStore CreateStore()
        {
            try
            {
                var directory = PathUtils.GetLevelCacheDirectoryInfo();
                if (!directory.Exists) directory.Create();

                return new DirectoryContentStore(directory, "level cache");
            }
            catch (Exception e)
            {
                BHLogger.LogWarning<LevelCacheService>(
                    $"No level cache on disk this session, levels will be parsed every time ({e.Message})");
                return null;
            }
        }

        // THE STAMP IS THE FILE'S OWN WRITE TIME, and pairing it with the length is what the key's
        // header explains. Both are read HERE rather than inside the pool, because "what has this
        // document's version become" is a question about a file system.

        /// <summary> Builds the key for a level folder, or an invalid one when that folder holds
        /// nothing this cache may answer for. </summary>
        public static LevelCacheKey KeyOf(DirectoryInfo levelDirectory)
        {
            if (levelDirectory == null) return default;

            try
            {
                // A protected level has an encrypted twin, and its presence is the whole test - the
                // passphrase is not this layer's business and does not have to be.
                if (PathUtils.FindProtectedDataFile(levelDirectory, FileNames.LevelFileBaseName) != null)
                    return default;

                var resolved = PathUtils.FindDataFile(levelDirectory, FileNames.LevelFileBaseName);
                if (resolved == null) return default;

                var file = resolved.Value.File;
                return new LevelCacheKey(levelDirectory.FullName, file.Length,
                    file.LastWriteTimeUtc.Ticks);
            }
            catch (Exception)
            {
                return default;
            }
        }

        /// <summary> The parsed level for this folder, or null when the cache cannot answer. </summary>
        public async UniTask<Level> TryGetAsync(DirectoryInfo levelDirectory, CancellationToken token)
        {
            var key = KeyOf(levelDirectory);
            if (!key.IsValid) return null;

            try
            {
                return await _pool.GetAsync(key, token);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                BHLogger.LogWarning<LevelCacheService>($"Level cache read failed ({e.Message})");
                return null;
            }
        }

        /// <summary> Remembers a level that was just parsed. Silent about everything that can go
        /// wrong: a level that fails to cache is a level that loads the ordinary way. </summary>
        public async UniTask PutAsync(DirectoryInfo levelDirectory, Level level, CancellationToken token)
        {
            var key = KeyOf(levelDirectory);
            if (!key.IsValid || level == null) return;

            try
            {
                await _pool.PutAsync(key, level, token);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                BHLogger.LogWarning<LevelCacheService>($"Level cache write failed ({e.Message})");
            }
        }

        // CALLED FROM EVERY WRITE AND EVERY DELETE, not from the buttons that reach them - the same
        // reasoning `BusyGateService` records for the busy slot. `LevelLoaderService` owns all four
        // of a level's write paths and `LevelBackupService` owns the fifth, so those five calls are
        // what makes the cache correct no matter which screen, shortcut or generator started it.
        //
        // The stamp would eventually catch a changed file on its own; this is what makes "eventually"
        // into "immediately", and what removes a whole class of question about clock resolution.

        /// <summary> Forgets everything cached for a level folder. </summary>
        public async UniTask InvalidateAsync(DirectoryInfo levelDirectory,
            CancellationToken token = default)
        {
            if (levelDirectory == null) return;

            try
            {
                await _pool.InvalidateAsync(levelDirectory.FullName, token);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                BHLogger.LogWarning<LevelCacheService>($"Level cache invalidation failed ({e.Message})");
            }
        }

        /// <summary> Drops the memory tier. The disk tier is what the next session reads and is left
        /// alone. </summary>
        public void ClearMemory() => _pool.Clear();
    }
}
