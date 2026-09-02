using System;
using System.IO;
using System.Reflection;
using System.Threading;
using BH.Core.Models;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Serialization;
using BH.SDK.Services.Crypto;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Versions;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Core.Services
{
    public class FileLoaderService
    {
        // SERIALIZING A LEVEL IS THE LONGEST PIECE OF PURE MANAGED WORK IN THE APP, and it used to run
        // on the main thread: `File.ReadAllBytesAsync` yielded, then `DeserializeEnvelope` blocked for
        // as long as the level was big. Nothing repainted while it did, so a loading screen would have
        // shown a frozen frame rather than a spinner. It moves to the thread pool because it is pure
        // managed work over POCO models - no Unity API, no NativeCollection - which is exactly what
        // `LevelStateBuilder.AddLevel` on the other side of the load is NOT.
        //
        // ONE LOCK, AND IT IS NOT ABOUT THIS CLASS. `SerializationService.GetDataSerializer` caches one
        // `IDataSerializer` per `SerializationType`, and each wraps a single shared `JsonSerializer`,
        // which is not thread-safe. On the main thread that never mattered; off it, two concurrent
        // callers would corrupt each other, and there are several (the four library services fetch in
        // batches, `RegistryManager` loads resources with `WhenAll`). It is static for the same reason
        // the serializer cache is shared, and costs nothing when uncontended.
        //
        // A PLAIN `lock` INSIDE THE POOL DELEGATE, never a `SemaphoreSlim` held across an `await`, and
        // that distinction cost a hung test to learn: an awaited acquire whose continuation is never
        // resumed - a cancelled caller, a test run killed mid-flight - never reaches its `Release`, and
        // a STATIC semaphore left taken deadlocks every serialization in the process until the domain
        // reloads. A `lock` is entered and exited inside one synchronous delegate, so there is no state
        // to strand. The cost is that a contended call parks a pool thread instead of yielding it,
        // which is the right trade for something this rarely contended.
        private static readonly object SerializerGate = new();

        private readonly SerializationService _serializationService;

        // The player's own fetch timeout, live off UserSettings - the same object and the same
        // reason as ResourceManager's two loaders. It exists here at all because a document is not
        // always a file any more: a level the game ships is read over UnityWebRequest, and
        // WebRequestUtils defaults to THREE SECONDS, which a multi-megabyte level.json on a cold
        // device does not finish in. A truncated read comes back as null, i.e. as a level that
        // simply is not there.
        private readonly GeneralSettings _generalSettings;


        private int Timeout => _generalSettings == null
            ? DefaultTimeout
            : Mathf.Max(1, Mathf.RoundToInt(_generalSettings.ResourceWebTimeout));

        /// <summary> Used when no settings were supplied, e.g. in tests. </summary>
        private const int DefaultTimeout = 5;

        public FileLoaderService(SerializationService serializationService,
            GeneralSettings generalSettings = null)
        {
            _serializationService = serializationService;
            _generalSettings = generalSettings;
        }

        public async UniTask<TValue> Load<TValue>(BasePathType pathType, string path, CancellationToken token = default)
        {
            var uri = PathUtils.GetPath(pathType, path);

            var json = await WebRequestUtils.LoadText(uri, 5, token);
            if (json == null) return default;

            try
            {
                var level = _serializationService.DeserializeData<TValue>(json);
                BHLogger.Log($"Load {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
                return level;
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Exception while loading json by uri {uri} ({e})", null, nameof(FileLoaderService));
                return default;
            }
        }

        public async UniTask Save<TValue>(BasePathType pathType, string path, TValue value,
            CancellationToken token = new())
        {
            var uri = PathUtils.GetPath(pathType, path);
            var text = _serializationService.SerializeData(value);
            await File.WriteAllTextAsync(uri, text, token);
            BHLogger.Log($"Save {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
        }

        // SYNCHRONOUS, AND ONLY FOR Application.quitting. Everything else here is async because
        // serializing is the longest piece of managed work in the app and must not freeze a frame -
        // but on the way out there is no next frame to protect, and an awaited write simply never
        // resumes: the editor tears the domain down, a build exits the process, and whatever was
        // still in flight is lost. That is acceptable for a setting the player just changed and not
        // for a session of statistics.
        //
        // Writes through a temporary file and then replaces, unlike Save above. A statistics file
        // is the accumulated history of everything the player has done, so a write interrupted
        // half-way must not be able to leave a truncated one behind - and the one moment this
        // method is called is exactly the moment the process is least likely to survive.

        /// <summary> Writes a document immediately, atomically, on the calling thread. </summary>
        public void SaveBlocking<TValue>(BasePathType pathType, string path, TValue value)
        {
            var uri = PathUtils.GetPath(pathType, path);

            try
            {
                var text = _serializationService.SerializeData(value);
                WriteAtomic(uri, text);
                BHLogger.Log($"Save {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Exception while saving {uri} ({e})", null, nameof(FileLoaderService));
            }
        }

        /// <summary> Writes a document atomically, off the main thread. </summary>
        public async UniTask SaveAtomic<TValue>(BasePathType pathType, string path, TValue value,
            CancellationToken token = default)
        {
            var uri = PathUtils.GetPath(pathType, path);
            var text = _serializationService.SerializeData(value);

            await UniTask.RunOnThreadPool(() => WriteAtomic(uri, text), cancellationToken: token);
            BHLogger.Log($"Save {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
        }

        // File.Replace refuses a destination that does not exist yet, so the first write is a plain
        // move. Both are atomic on every platform this ships to; what neither is, is safe against a
        // second writer - one slot per document is the caller's contract, not this method's.
        //
        // WHAT THIS IS ATOMIC AGAINST, PRECISELY: a process that dies between the two steps. The
        // rename either happened or it did not, so no reader ever sees half a document. It is NOT
        // durability, and the five things below are the difference. None of them is a defect in what
        // ships today - statistics is the only caller, and losing a session of it costs a player some
        // numbers - but each becomes one the day something that matters more takes this path.
        //
        // TODO (1) NO FLUSH TO DISK. WriteAllText returns once the OS has the bytes, not once the
        // drive does, and File.Replace only reorders metadata - so a power cut (as opposed to a
        // process crash) can leave the new name pointing at a file whose contents never landed,
        // which on most filesystems reads back as zero bytes. A real guarantee needs the temporary
        // file flushed (FileStream.Flush(true)) BEFORE the replace, and on POSIX the directory
        // entry flushed after it. Measure first: an fsync per write is milliseconds, and this runs
        // every thirty seconds.
        //
        // TODO (2) AN ORPHANED .tmp IS NEVER CLEANED UP OR CLAIMED. Dying between the write and the
        // replace leaves `<name>.json.tmp` next to the document forever: nothing sweeps it, and
        // nothing reads it back either - so the one copy that may hold the newest data is also the
        // one nothing looks at. Decide which it is (sweep on load, or prefer it when the main file
        // is missing) rather than leaving both unanswered.
        //
        // TODO (3) UNVERIFIED ON MOBILE, WHICH IS A FIRST-CLASS TARGET. File.Replace is documented
        // for NTFS and behaves on desktop; on Android's app-private storage it is untested here, and
        // on a FAT32 SD card or a network path it can throw outright. A platform where it throws
        // currently loses the write entirely, since the catch in SaveBlocking only logs. Establish
        // what happens there and fall back to delete-then-move if it does not hold.
        //
        // TODO (4) settings.json STILL WRITES NON-ATOMICALLY through Save/DebounceSave. The argument
        // for atomicity is weaker there (a lost settings file resets to defaults rather than losing
        // history) but it is not zero, and having two write paths with different guarantees is how
        // the weaker one gets picked by accident. Either route it here or write down why it stays.
        //
        // TODO (5) THE ONE-WRITER CONTRACT IS UNCHECKED. Two concurrent writers to one path race on
        // the same .tmp name and can replace each other's bytes; today StatisticsStore is the only
        // caller and serializes its own writes, so nothing enforces it. A per-path guard (the shape
        // BusyGateService already has for level writes) is the fix if a second caller appears.
        private static void WriteAtomic(string uri, string text)
        {
            var directory = Path.GetDirectoryName(uri);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            var temporary = uri + ".tmp";
            File.WriteAllText(temporary, text);

            if (File.Exists(uri)) File.Replace(temporary, uri, null);
            else File.Move(temporary, uri);
        }

        // Envelope (versioned, format-agnostic) read/write - used for anything that needs Blob
        // support and/or migration, unlike Load/Save above which are JSON-only plain text. TValue
        // must carry a [DataVersion] attribute (every aggregate root - Level, LevelMeta, ThemeData,
        // EffectData, ... - already does); this is the first real caller of
        // IDataSerializer.SerializeEnvelope/DeserializeEnvelope in the app, wiring up serializer
        // machinery that previously only existed in the SDK unused by Core.
        public async UniTask<(TValue Value, SerializationType Format)> LoadEnvelope<TValue>(
            DirectoryInfo directory, string baseFileName, CancellationToken token = default)
        {
            var resolved = PathUtils.FindDataFile(directory, baseFileName);
            if (resolved == null) return (default, SerializationType.Json);

            var (file, format) = resolved.Value;
            try
            {
                var bytes = await File.ReadAllBytesAsync(file.FullName, token);
                var value = await DeserializePayload<TValue>(bytes, format, token);
                BHLogger.Log($"Load {typeof(TValue).Name} at {file.FullName}", null, nameof(FileLoaderService));
                return (value, format);
            }
            // A cancelled load is the caller walking away, not a broken file. Folding it into the
            // catch below logged an error per remaining level every time the browser closed
            // mid-scan, and left the scan itself running against a token nobody was waiting on.
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Exception while loading envelope at {file.FullName} ({e})", null,
                    nameof(FileLoaderService));
                return (default, format);
            }
        }

        // THE SAME ENVELOPE, READ WHERE THERE IS NO DIRECTORY. A level the game ships lives inside
        // StreamingAssets, which on Android is a set of zip entries rather than a folder:
        // File.Exists answers false for every one of them and Directory.GetFiles throws outright.
        // So neither half of LoadEnvelope above survives here - and rather than port the extension
        // probe to web requests (two round trips per level to learn which of .json/.blob exists),
        // the FORMAT BECOMES AN INPUT. index.json states it, which is what makes the probe
        // unnecessary instead of merely cheaper.
        //
        // There is deliberately no protected twin: a builtin level may not be encrypted at all, and
        // the baker refuses to ship one that is.

        /// <summary> Reads an envelope from a base URI plus a known format, with no directory and no
        /// extension probing. </summary>
        public async UniTask<TValue> LoadEnvelopeUri<TValue>(string baseUri, string baseFileName,
            SerializationType format, CancellationToken token = default)
        {
            var uri = ResourceUtils.CombineUri(baseUri, baseFileName + format.ToFileExtension());
            if (uri == null) return default;

            var bytes = await WebRequestUtils.LoadBytes(uri, Timeout, token);
            if (bytes == null)
            {
                BHLogger.LogWarning($"Can't read {typeof(TValue).Name} envelope at {uri}", null,
                    nameof(FileLoaderService));
                return default;
            }

            try
            {
                var value = await DeserializePayload<TValue>(bytes, format, token);
                BHLogger.Log($"Load {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
                return value;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Exception while loading envelope at {uri} ({e})", null,
                    nameof(FileLoaderService));
                return default;
            }
        }

        public async UniTask SaveEnvelope<TValue>(DirectoryInfo directory, string baseFileName, TValue value,
            SerializationType format, CancellationToken token = default)
        {
            var attribute = typeof(TValue).GetCustomAttribute<DataVersionAttribute>();
            if (attribute == null)
                throw new InvalidOperationException(
                    $"{typeof(TValue).Name} has no [DataVersion] attribute, can't be saved as an envelope.");

            var bytes = await SerializePayload(attribute, value, format, token);

            var extension = format.ToFileExtension();
            var fileName = Path.Combine(directory.FullName, baseFileName + extension);
            await File.WriteAllBytesAsync(fileName, bytes, token);
            DeleteOtherFormats(directory, baseFileName, baseFileName + extension);
            BHLogger.Log($"Save {typeof(TValue).Name} at {fileName}", null, nameof(FileLoaderService));
        }

        #region Protected documents

        // ONLY A LEVEL DOCUMENT IS EVER ENCRYPTED, which is why this is a pair of methods rather than
        // a flag on the two above: a theme, an effect, a shape and a prefab are library files shared
        // across levels, and a protected one would be a file the library cannot list. What is
        // protected is the level's CONTENT - its metadata, its cover and its media stay readable, so
        // a browser still draws the card and asks for the passphrase only when the level is opened.
        //
        // THE ENCRYPTED TWIN WINS WHEN BOTH ARE PRESENT. DeleteOtherFormats guarantees they never
        // both are, so this only decides what happens when something outside this code put a stale
        // plain file back - a restored backup, a hand-copied folder, an unpacked export. Preferring
        // the plain one there would open a protected level without asking, which is the one outcome
        // the feature exists to prevent.
        //
        // Nothing here throws for a wrong passphrase: which of the failures happened is a sentence
        // shown to a player, and none of them is exceptional.

        /// <summary> Reads a document that may be protected, saying why rather than throwing. </summary>
        public async UniTask<ProtectedEnvelope<TValue>> LoadEnvelopeProtected<TValue>(
            DirectoryInfo directory, string baseFileName, char[] passphrase, CancellationToken token = default)
        {
            var encrypted = PathUtils.FindProtectedDataFile(directory, baseFileName);
            if (encrypted == null)
            {
                var plain = PathUtils.FindDataFile(directory, baseFileName);
                if (plain == null) return ProtectedEnvelope<TValue>.Failed(ProtectedLoadResult.NotFound);

                var (value, format) = await LoadEnvelope<TValue>(directory, baseFileName, token);
                return value == null
                    ? ProtectedEnvelope<TValue>.Failed(ProtectedLoadResult.Damaged, format)
                    : new ProtectedEnvelope<TValue>(value, format, false, ProtectedLoadResult.Ok);
            }

            var (file, encryptedFormat) = encrypted.Value;
            if (passphrase == null || passphrase.Length == 0)
                return ProtectedEnvelope<TValue>.Failed(ProtectedLoadResult.PassphraseRequired,
                    encryptedFormat, wasProtected: true);

            byte[] plaintext;
            try
            {
                var bytes = await File.ReadAllBytesAsync(file.FullName, token);
                var opened = await DecryptPayload(bytes, passphrase, token);

                if (!opened.Outcome.IsOk)
                    return ProtectedEnvelope<TValue>.Failed(Translate(opened.Outcome.Result),
                        encryptedFormat, wasProtected: true);

                plaintext = opened.Plaintext;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Exception while opening {file.FullName} ({e})", null, nameof(FileLoaderService));
                return ProtectedEnvelope<TValue>.Failed(ProtectedLoadResult.Damaged, encryptedFormat, true);
            }

            try
            {
                var value = await DeserializePayload<TValue>(plaintext, encryptedFormat, token);
                BHLogger.Log($"Load {typeof(TValue).Name} at {file.FullName}", null, nameof(FileLoaderService));

                return value == null
                    ? ProtectedEnvelope<TValue>.Failed(ProtectedLoadResult.Damaged, encryptedFormat, true)
                    : new ProtectedEnvelope<TValue>(value, encryptedFormat, true, ProtectedLoadResult.Ok);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                // It decrypted and would not deserialize: the passphrase was right and the document
                // inside is not one of ours.
                BHLogger.LogError($"Exception while reading {file.FullName} ({e})", null, nameof(FileLoaderService));
                return ProtectedEnvelope<TValue>.Failed(ProtectedLoadResult.Damaged, encryptedFormat, true);
            }
        }

        /// <summary> Writes a document behind a passphrase - or without one, which is how protection
        /// is removed, since the sweep below then deletes the encrypted twin. </summary>
        public async UniTask SaveEnvelopeProtected<TValue>(DirectoryInfo directory, string baseFileName,
            TValue value, SerializationType format, char[] passphrase, CancellationToken token = default)
        {
            if (passphrase == null || passphrase.Length == 0)
            {
                await SaveEnvelope(directory, baseFileName, value, format, token);
                return;
            }

            var attribute = typeof(TValue).GetCustomAttribute<DataVersionAttribute>();
            if (attribute == null)
                throw new InvalidOperationException(
                    $"{typeof(TValue).Name} has no [DataVersion] attribute, can't be saved as an envelope.");

            var bytes = await SerializePayload(attribute, value, format, token);

            var innerName = baseFileName + format.ToFileExtension();
            var encrypted = await EncryptPayload(bytes, innerName, passphrase, token);

            var written = innerName + FileNames.EncryptedExtension;
            var fileName = Path.Combine(directory.FullName, written);

            await File.WriteAllBytesAsync(fileName, encrypted, token);
            DeleteOtherFormats(directory, baseFileName, written);
            BHLogger.Log($"Save {typeof(TValue).Name} at {fileName}", null, nameof(FileLoaderService));
        }

        // Both halves run on the pool for the reason serialization already does: OpenPGP stretches
        // the passphrase through millions of bytes of SHA-256 on purpose, which is a frozen frame on
        // the main thread and nothing at all off it.
        private static async UniTask<(PgpOpenOutcome Outcome, byte[] Plaintext)> DecryptPayload(
            byte[] bytes, char[] passphrase, CancellationToken token)
        {
            // The delegate is typed rather than inferred: UniTask.RunOnThreadPool offers both a
            // Func<UniTask<T>> and a Func<Task<T>> overload, and an async lambda matches neither
            // unambiguously.
            Func<UniTask<(PgpOpenOutcome, byte[])>> work = async () =>
            {
                using var source = new MemoryStream(bytes, false);
                using var plaintext = new MemoryStream();

                var outcome = await PgpSymmetricService.TryDecryptAsync(source, plaintext, passphrase,
                    PgpSymmetricService.DefaultDecompressionLimit, token);

                return (outcome, plaintext.ToArray());
            };

            return await UniTask.RunOnThreadPool(work, cancellationToken: token);
        }

        private static async UniTask<byte[]> EncryptPayload(byte[] bytes, string innerName,
            char[] passphrase, CancellationToken token)
        {
            Func<UniTask<byte[]>> work = async () =>
            {
                using var buffer = new MemoryStream();

                await PgpSymmetricService.EncryptBytesAsync(bytes, buffer, passphrase,
                    PgpEncryptOptions.ForDocument(innerName), token);

                return buffer.ToArray();
            };

            return await UniTask.RunOnThreadPool(work, cancellationToken: token);
        }

        private static ProtectedLoadResult Translate(PgpOpenResult result)
        {
            switch (result)
            {
                case PgpOpenResult.WrongPassphrase: return ProtectedLoadResult.WrongPassphrase;
                case PgpOpenResult.Tampered: return ProtectedLoadResult.Damaged;
                case PgpOpenResult.NotOpenPgp: return ProtectedLoadResult.Damaged;
                default: return ProtectedLoadResult.Unsupported;
            }
        }

        #endregion

        // The serializer is resolved on the CALLING thread, never inside the delegate: resolving one
        // writes into `SerializationService`'s own cache, so it is exactly the thing that must not race.
        // What crosses onto the pool is the pure conversion, and `RunOnThreadPool` returns to the main
        // thread on the way out, so every caller carries on where it was.

        /// <summary> Deserializes an envelope's payload off the main thread. </summary>
        private async UniTask<TValue> DeserializePayload<TValue>(byte[] bytes, SerializationType format,
            CancellationToken token)
        {
            var serializer = _serializationService.GetDataSerializer(format);

            // WATCHING THIS READ WAS TRIED AND WITHDRAWN, and the note is here so it is not tried
            // again the same way. A `ReadObserver` was handed to the SDK's serializer and a
            // `JsonTextReader` subclass called it once per token, to make a 15-second parse
            // cancellable and give it an honest percentage. Levels of a megabyte or more then
            // deserialized to an EMPTY level - every collection default-constructed - while smaller
            // ones were fine, so nothing in the test suite saw it: the SDK's own serialization
            // tests call the serializer directly and never pass an observer.
            //
            // What it cost is worth stating: the empty level was written into the level cache,
            // which made a broken parse survive restarts and look like the cache's fault. Anything
            // that changes how a level is READ has to be locked by a test that compares the result
            // against the same read WITHOUT the change - see docs/issues/LOADING_HISTORY.md §9.
            return await UniTask.RunOnThreadPool(() =>
            {
                lock (SerializerGate)
                    return serializer.DeserializeEnvelope(bytes, typeof(TValue)).GetPayload<TValue>();
            }, cancellationToken: token);
        }

        /// <summary> Serializes a value into an envelope's bytes off the main thread. </summary>
        private async UniTask<byte[]> SerializePayload<TValue>(DataVersionAttribute attribute, TValue value,
            SerializationType format, CancellationToken token)
        {
            var serializer = _serializationService.GetDataSerializer(format);
            var envelope = new EnvelopeData(attribute.Version, value);

            return await UniTask.RunOnThreadPool(() =>
            {
                lock (SerializerGate)
                    return serializer.SerializeEnvelope(attribute.Domain, envelope);
            }, cancellationToken: token);
        }

        // One (directory, baseFileName) pair means exactly ONE file on disk, and this is what enforces
        // it. Writing level.blob next to an existing level.json used to leave both there, and
        // PathUtils.FindDataFile prefers .json unconditionally - so a format change wrote a file
        // nothing would ever read again and kept loading the stale one. Runs after the write, never
        // before: a failed write must not take the only copy with it. Every JSON mode shares ".json",
        // so switching between those two overwrites rather than deletes.
        // THE ENCRYPTED TWIN IS PART OF THE SAME RULE, and forgetting it is the exact bug this
        // method exists to prevent, one layer down: removing a level's protection writes level.json
        // and would leave level.json.gpg beside it, where PathUtils' probe finds the encrypted one
        // and asks for a passphrase the author has just deleted. So the sweep names FILES rather
        // than extensions, and every format contributes two of them.
        private static void DeleteOtherFormats(DirectoryInfo directory, string baseFileName, string writtenFileName)
        {
            foreach (SerializationType other in Enum.GetValues(typeof(SerializationType)))
            {
                var extension = other.ToFileExtension();

                DeleteIfStale(directory, baseFileName + extension, writtenFileName);
                DeleteIfStale(directory, baseFileName + extension + FileNames.EncryptedExtension, writtenFileName);
            }
        }

        private static void DeleteIfStale(DirectoryInfo directory, string fileName, string writtenFileName)
        {
            if (fileName == writtenFileName) return;

            var stale = new FileInfo(Path.Combine(directory.FullName, fileName));
            if (!stale.Exists) return;

            try
            {
                stale.Delete();
                BHLogger.Log($"Removed stale {stale.Name}", null, nameof(FileLoaderService));
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Can't remove stale {stale.FullName} ({e})", null, nameof(FileLoaderService));
            }
        }

        // Shared for ALL functions because disk write resource is limited
        private static CancellationTokenSource debounceSharedTokenSource = new();

        public async UniTask DebounceSave<TValue>(BasePathType pathType, string path, TValue value,
            float delay = 0.5f, CancellationToken token = default)
        {
            try
            {
                await UniTask.WaitForSeconds(delay, cancellationToken: token);

                debounceSharedTokenSource.Cancel();
                debounceSharedTokenSource = new CancellationTokenSource();

                await Save(pathType, path, value, debounceSharedTokenSource.Token);
            }
            catch (OperationCanceledException)
            {
            }
        }
    }
}