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
using BH.SDK.Utils;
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

        /// <summary> Suffix of the buffer a write lands in before it is renamed over the document. </summary>
        private const string TemporarySuffix = ".tmp";

        // File.WriteAllText's own encoding, spelled out because this class writes bytes now: the
        // default emits no BOM, and a settings.json that gained one would be a different file to
        // everything that has ever read it.
        private static readonly System.Text.UTF8Encoding Utf8NoBom = new(false);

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

            // Reading a document is where its own leftovers are collected - see WriteAtomic. Guarded
            // on the directory existing rather than on the platform, which is what makes it a no-op
            // for a StreamingAssets path that is a zip entry on Android rather than a folder.
            SweepTemporaries(Path.GetDirectoryName(uri), Path.GetFileName(uri));

            var json = await WebRequestUtils.LoadText(uri, 5, token);
            if (json == null) return default;

            try
            {
                var level = _serializationService.DeserializeData<TValue>(json);
                BHLogger.Log($"Load {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
                return level;
            }
            catch (Exception e) when (e is not NewerGenerationException)
            {
                BHLogger.LogError($"Exception while loading json by uri {uri} ({e})", null, nameof(FileLoaderService));
                return default;
            }
        }

        // BUFFERED, and settings.json is the document that argument was written for: it is one
        // slider away from correct again, and it is rewritten on every drag of that slider - so an
        // fsync here would be a guarantee against power loss in a window the next keystroke
        // overwrites anyway. What it DOES get, which it did not before, is atomicity: it used to be
        // written straight over itself, so a crash mid-write left a truncated settings file that
        // reads back as no settings at all.

        // THE SETTINGS HALF OF SuppressGameSaves IS GATED HERE, because this is where every write of
        // settings.json converges: the seed at boot calls Save, and the seven screens that change a
        // setting call DebounceSave, which ends here too. Core cannot see the service that owns the
        // mode (Services.Shared's GameSavesService), so that service pushes its answer DOWN into this
        // flag. The statistics half is gated by StatisticsStore's own flushes, which read the same
        // flag. Everything the player does with LEVELS goes through other methods and is not gated.

        /// <summary> True while the game must write none of its own saves. Checked here for
        /// <c>settings.json</c> and by the statistics store for its files; set by GameSavesService. </summary>
        public bool GameSavesSuppressed { get; set; }

        // WHAT THE PLAYER SEES OF A SETTINGS WRITE: Services.Root's SaveIndicatorView flashes an icon
        // on it. Raised on the main thread after the file is on disk, never for a write the
        // suppression skipped - the icon claims the change survived, so it must only answer one that did.

        /// <summary> Raised on the main thread each time <c>settings.json</c> was written. </summary>
        public event Action SettingsWritten;

        private void NotifyWritten(string path)
        {
            if (path == FileNames.SettingsFileName) SettingsWritten?.Invoke();
        }

        /// <summary> Writes a document atomically, off the main thread. Writes nothing for
        /// <c>settings.json</c> while <see cref="GameSavesSuppressed"/> holds. </summary>
        public async UniTask Save<TValue>(BasePathType pathType, string path, TValue value,
            CancellationToken token = new())
        {
            if (GameSavesSuppressed && path == FileNames.SettingsFileName)
            {
                BHLogger.Log($"Game saves are suppressed - {path} was not written", null, nameof(FileLoaderService));
                return;
            }

            var uri = PathUtils.GetPath(pathType, path);
            var text = _serializationService.SerializeData(value);

            await UniTask.RunOnThreadPool(() => WriteAtomic(uri, text, WriteDurability.Buffered),
                cancellationToken: token);
            BHLogger.Log($"Save {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
            NotifyWritten(path);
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
                WriteAtomic(uri, text, WriteDurability.Flushed);
                BHLogger.Log($"Save {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
                NotifyWritten(path);
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Exception while saving {uri} ({e})", null, nameof(FileLoaderService));
            }
        }

        // BUFFERED, unlike SaveBlocking, and the two callers are the reason: this one is the
        // statistics tick, which runs every thirty seconds with the next one already coming, while
        // that one is the last write of the session and has nothing after it.

        /// <summary> Writes a document atomically, off the main thread. </summary>
        public async UniTask SaveAtomic<TValue>(BasePathType pathType, string path, TValue value,
            CancellationToken token = default)
        {
            var uri = PathUtils.GetPath(pathType, path);
            var text = _serializationService.SerializeData(value);

            await UniTask.RunOnThreadPool(() => WriteAtomic(uri, text, WriteDurability.Buffered),
                cancellationToken: token);
            BHLogger.Log($"Save {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
        }

        // ONE WRITE PRIMITIVE, AND EVERY SAVE IN THIS CLASS GOES THROUGH IT. There used to be three
        // - this one for statistics, File.WriteAllTextAsync for settings.json, File.WriteAllBytesAsync
        // for a level, its metadata and every backup - which meant the most valuable document the
        // game holds was the one written straight over itself, and a crash mid-write left a truncated
        // level with the previous bytes already gone. Two guarantees living side by side is also how
        // the weaker one gets picked by accident for something new, which is the defect this shape
        // removes rather than promises against.
        //
        // WHAT IT IS ATOMIC AGAINST, PRECISELY: a process that dies at any point. The bytes land
        // under a temporary name and the rename either happened or it did not, so no reader ever
        // sees half a document. Power loss is the other failure and is answered separately, by
        // WriteDurability - see that file for which documents ask for which and why.
        //
        // THE TEMPORARY NAME CARRIES A RANDOM TAG (<name>.<8 hex>.tmp) rather than being <name>.tmp,
        // and that is what makes a second writer harmless instead of corrupting: two writers to one
        // path used to fill the SAME buffer file and replace each other's bytes, so the document
        // could end up half of one and half of the other. With a tag per write, the loser's bytes
        // are simply overwritten whole by the winner - honest last-writer-wins, never a mixture.
        // Which writer should have gone second is still the CALLER's question: one slot per document
        // is the contract here, and BusyGateService is what the level paths already enforce it with.
        //
        // AN ORPHANED TEMPORARY IS SWEPT ON READ, NEVER READ BACK. Dying between the write and the
        // rename leaves one behind, and it is tempting to prefer it when the document is missing -
        // but nothing about a temporary file says whether it was finished, so reading one is reading
        // a file that may be half a document, which is the exact thing this whole method exists to
        // stop a reader ever seeing. So it is garbage, and every read of a document sweeps its own
        // leftovers. The sweep must not run while that document is being written, which is the
        // one-writer contract above restated rather than a new rule.
        private static void WriteAtomic(string uri, string text, WriteDurability durability)
            => WriteAtomic(uri, Utf8NoBom.GetBytes(text), durability);

        /// <summary> The same atomic write, for a small document that does not go through
        /// <see cref="SerializationService"/> (<c>local.json</c>). Throws when the write did not land. </summary>
        public static void WriteTextAtomic(string path, string text,
            WriteDurability durability = WriteDurability.Buffered)
            => WriteAtomic(path, text, durability);

        private static void WriteAtomic(string uri, byte[] bytes, WriteDurability durability)
        {
            var directory = Path.GetDirectoryName(uri);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            var temporary = uri + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + TemporarySuffix;

            // Flush(true) asks the DRIVE to take the bytes, not just the OS, and it has to happen
            // before the rename: a rename recorded ahead of the data it points at is exactly how a
            // power cut produces a zero-length document under a name that reads as fine.
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                if (durability == WriteDurability.Flushed) stream.Flush(true);
            }

            try
            {
                Commit(temporary, uri);
            }
            catch
            {
                // The document is untouched - the failure was the rename - so the only thing left
                // behind is the buffer, and leaving it would be an orphan nothing sweeps until the
                // next read. Rethrow: a write that did not land must not look like one that did.
                TryDelete(temporary);
                throw;
            }
        }

        // TWO TIERS, AND ONLY THE FIRST IS ATOMIC. File.Replace is documented for NTFS and is what
        // desktop takes; on Android's app-private storage it is untested here and on a FAT32 card or
        // a network path it can throw outright, which used to lose the write entirely because the
        // only catch above it just logged. Delete-then-move is the fallback and is NOT atomic - a
        // crash in its gap leaves no document at all, which is still better than a truncated one -
        // so it only runs where Replace refused, and it says so in the log when it does.
        //
        // File.Move(source, destination, overwrite) would be an atomic fallback (a rename(2) on
        // POSIX, a MoveFileEx on Windows) and is deliberately NOT used: that overload arrived in
        // .NET Core 3.0 and Unity compiles this against .NET Standard 2.1, where File.Move takes
        // two arguments and nothing else. Reach for it the day the runtime moves.
        private static void Commit(string temporary, string uri)
        {
            if (!File.Exists(uri))
            {
                File.Move(temporary, uri);
                return;
            }

            try
            {
                File.Replace(temporary, uri, null);
                return;
            }
            catch (Exception e)
            {
                BHLogger.LogWarning($"File.Replace refused {uri} ({e.GetType().Name}), moving instead",
                    null, nameof(FileLoaderService));
            }

            File.Delete(uri);
            File.Move(temporary, uri);
        }

        // The buffer of a write that never finished. Named by the DOCUMENT rather than by extension,
        // so one call covers every format a base name can be written in - `level.*.tmp` finds the
        // leftovers of a .json write and of a .blob one alike, and of the encrypted twin of either.
        private static void SweepTemporaries(string directory, string baseName)
        {
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return;

            string[] found;
            try
            {
                found = Directory.GetFiles(directory, baseName + ".*" + TemporarySuffix);
            }
            catch (Exception)
            {
                return;
            }

            foreach (var path in found)
            {
                // The pattern is DOS-style and matches a longer extension than it names, so the
                // suffix is checked again rather than trusted.
                if (!path.EndsWith(TemporarySuffix, StringComparison.Ordinal)) continue;

                if (TryDelete(path))
                    BHLogger.Log($"Removed orphaned {Path.GetFileName(path)}", null, nameof(FileLoaderService));
            }
        }

        private static bool TryDelete(string path)
        {
            try
            {
                File.Delete(path);
                return true;
            }
            catch (Exception e)
            {
                BHLogger.LogWarning($"Can't remove {path} ({e.GetType().Name})", null, nameof(FileLoaderService));
                return false;
            }
        }

        // Envelope (versioned, format-agnostic) read/write - used for anything that needs Blob
        // support and/or migration, unlike Load/Save above which are JSON-only plain text. TValue
        // must carry a [ModelGeneration] attribute (every aggregate root - Level, LevelMeta, ThemeData,
        // EffectData, ... - already does); this is the first real caller of
        // IDataSerializer.SerializeEnvelope/DeserializeEnvelope in the app, wiring up serializer
        // machinery that previously only existed in the SDK unused by Core.
        public async UniTask<(TValue Value, SerializationType Format)> LoadEnvelope<TValue>(
            DirectoryInfo directory, string baseFileName, CancellationToken token = default,
            SerializationReport report = null)
        {
            SweepTemporaries(directory.FullName, baseFileName);

            var resolved = PathUtils.FindDataFile(directory, baseFileName);
            if (resolved == null) return (default, SerializationType.Json);

            var (file, format) = resolved.Value;
            try
            {
                var bytes = await File.ReadAllBytesAsync(file.FullName, token);
                var value = await DeserializePayload<TValue>(bytes, format, token, report);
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
            // A NEWER FILE IS NOT A BROKEN ONE: it goes up unswallowed, so the caller can tell the player
            // to update instead of opening a default in its place.
            catch (Exception e) when (e is not NewerGenerationException)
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
            SerializationType format, CancellationToken token = default, SerializationReport report = null)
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
                var value = await DeserializePayload<TValue>(bytes, format, token, report);
                BHLogger.Log($"Load {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
                return value;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e) when (e is not NewerGenerationException)
            {
                BHLogger.LogError($"Exception while loading envelope at {uri} ({e})", null,
                    nameof(FileLoaderService));
                return default;
            }
        }

        public async UniTask SaveEnvelope<TValue>(DirectoryInfo directory, string baseFileName, TValue value,
            SerializationType format, CancellationToken token = default)
        {
            var bytes = await SerializeEnvelopeBytes(value, format, token);
            await WriteEnvelopeBytes(directory, baseFileName, bytes, format, null, typeof(TValue).Name, token);
        }

        // SERIALIZING AND WRITING ARE TWO CALLS BECAUSE ONE PAYLOAD CAN REACH TWO FILES. An autosave
        // writes the same level twice - once into `backups/` and once into the level's own folder -
        // and it used to walk the model for each of them, which is the whole serialization and the
        // whole payload buffer, twice, for bytes that are identical by construction. The pair above
        // is what every other caller still sees; a caller holding one payload for two destinations
        // calls the halves itself.

        /// <summary> The envelope's bytes, off the main thread, for a caller that will write them. </summary>
        public async UniTask<byte[]> SerializeEnvelopeBytes<TValue>(TValue value, SerializationType format,
            CancellationToken token = default)
        {
            var attribute = typeof(TValue).GetCustomAttribute<ModelGenerationAttribute>();
            if (attribute == null)
                throw new InvalidOperationException(
                    $"{typeof(TValue).Name} has no [ModelGeneration] attribute, can't be saved as an envelope.");

            return await SerializePayload(attribute, value, format, token);
        }

        // The PASSPHRASE decides which of the two files this writes, exactly as the two public save
        // methods do - and the encryption is NOT shareable between two destinations the way the
        // payload is: EncryptPayload binds the plaintext to the name it is written under, so the same
        // level and the same passphrase produce different bytes in `backups/` and in the level folder.
        //
        // `label` names the model in the log line alone. The bytes have lost their type by the time
        // they get here, and a log saying "Save envelope" of a level and of its metadata alike is a
        // log that stops answering which write went wrong.

        /// <summary> Writes an already-serialized envelope, encrypting it when a passphrase is given. </summary>
        public async UniTask WriteEnvelopeBytes(DirectoryInfo directory, string baseFileName, byte[] payload,
            SerializationType format, char[] passphrase = null, string label = null,
            CancellationToken token = default)
        {
            var extension = format.ToFileExtension();
            var written = baseFileName + extension;
            var bytes = payload;

            if (passphrase is { Length: > 0 })
            {
                bytes = await EncryptPayload(payload, written, passphrase, token);
                written += FileNames.EncryptedExtension;
            }

            var fileName = Path.Combine(directory.FullName, written);

            // FLUSHED, because this is the path a level, its metadata and every backup take: what a
            // lost write costs here is authoring nobody can reproduce, which is the whole of the
            // question WriteDurability asks.
            //
            // THE SWEEP RIDES ALONG ON THE POOL THREAD rather than running after the await. Every
            // `await` here resumes on the main thread, so a sweep left outside this lambda probes a
            // directory and deletes a file in the middle of a frame - on the autosave path, four
            // times per copy. It still runs after the write and never before, which is the whole of
            // what DeleteOtherFormats' own header asks for.
            await UniTask.RunOnThreadPool(() =>
            {
                WriteAtomic(fileName, bytes, WriteDurability.Flushed);
                DeleteOtherFormats(directory, baseFileName, written);
            }, cancellationToken: token);

            BHLogger.Log($"Save {label ?? "envelope"} at {fileName}", null, nameof(FileLoaderService));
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
            DirectoryInfo directory, string baseFileName, char[] passphrase, CancellationToken token = default,
            SerializationReport report = null)
        {
            SweepTemporaries(directory.FullName, baseFileName);

            var encrypted = PathUtils.FindProtectedDataFile(directory, baseFileName);
            if (encrypted == null)
            {
                var plain = PathUtils.FindDataFile(directory, baseFileName);
                if (plain == null) return ProtectedEnvelope<TValue>.Failed(ProtectedLoadResult.NotFound);

                TValue value;
                SerializationType format;
                try
                {
                    (value, format) = await LoadEnvelope<TValue>(directory, baseFileName, token, report);
                }
                catch (NewerGenerationException e)
                {
                    BHLogger.LogWarning($"{plain.Value.File.FullName} is newer than this build ({e.Message})", null,
                        nameof(FileLoaderService));
                    return ProtectedEnvelope<TValue>.Newer(e, plain.Value.Format);
                }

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
                var value = await DeserializePayload<TValue>(plaintext, encryptedFormat, token, report);
                BHLogger.Log($"Load {typeof(TValue).Name} at {file.FullName}", null, nameof(FileLoaderService));

                return value == null
                    ? ProtectedEnvelope<TValue>.Failed(ProtectedLoadResult.Damaged, encryptedFormat, true)
                    : new ProtectedEnvelope<TValue>(value, encryptedFormat, true, ProtectedLoadResult.Ok);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (NewerGenerationException e)
            {
                BHLogger.LogWarning($"{file.FullName} is newer than this build ({e.Message})", null,
                    nameof(FileLoaderService));
                return ProtectedEnvelope<TValue>.Newer(e, encryptedFormat, true);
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
            var bytes = await SerializeEnvelopeBytes(value, format, token);
            await WriteEnvelopeBytes(directory, baseFileName, bytes, format, passphrase, typeof(TValue).Name,
                token);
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
            CancellationToken token, SerializationReport report = null)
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
            // THE COLLECTOR IS OPENED HERE RATHER THAN BY THE CALLER, and the hop below is why: a
            // caller that opened it around its own `await` would install it on the thread that does
            // none of the reading, and would also leave it installed afterwards - an ambient value
            // set before a suspension does not come back when the continuation restores it. Inside
            // the delegate the whole scope is synchronous, so it covers exactly the read and nothing
            // else. A null report means nobody asked, which is every read the game ordinarily does.
            return await UniTask.RunOnThreadPool(() =>
            {
                using (report == null ? null : SerializationReport.Begin(report))
                {
                    lock (SerializerGate)
                        return serializer.DeserializeEnvelope(bytes, typeof(TValue)).GetPayload<TValue>();
                }
            }, cancellationToken: token);
        }

        // A LEVEL IS WRITTEN WITHOUT ITS PREFAB COPIES, and this is the one place that decides it.
        // A placement's materialized children are rebuildable from pfid + ids + mod, so they stop
        // reaching the file and are expanded again on the way back in (LevelLoaderService) - worth
        // 62-82% of four corpus levels' bytes. The type test sits HERE rather than in
        // LevelLoaderService because this is the choke point every envelope write funnels through:
        // the editor's save, Save As, a protection change, a level copy, and LevelBackupService,
        // which never goes near the loader. Putting it one layer up would leave backups fat.
        // Thin() shares every instance it does not have to replace and modifies nothing, so a caller
        // still holding the live level is safe - it is not a substitute for the snapshot a save
        // already takes, only a guarantee that this step is not what tears one.

        /// <summary> Serializes a value into an envelope's bytes off the main thread. </summary>
        private async UniTask<byte[]> SerializePayload<TValue>(ModelGenerationAttribute attribute, TValue value,
            SerializationType format, CancellationToken token)
        {
            var serializer = _serializationService.GetDataSerializer(format);
            var payload = value is Level level ? PrefabVirtualizationUtils.Thin(level) : (object)value;
            var envelope = new EnvelopeData(attribute.Generation, payload);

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

        // A DEBOUNCED WRITE IS A PROMISE THE PROCESS MAY NOT LIVE TO KEEP. On a phone the app is
        // backgrounded the moment the player switches away, and Android may kill a backgrounded
        // process without another frame - so a setting changed within the delay of leaving was
        // simply never written, and came back as whatever the file held before. The newest pending
        // write is therefore remembered, and FlushPendingBlocking writes it synchronously when the
        // app loses focus or quits (Services.Root's PendingSaveFlushService). A flushed write is
        // marked, so the debounce that scheduled it skips its own write when its delay runs out.

        private sealed class PendingWrite
        {
            public Action Write;
            public bool Flushed;
        }

        private PendingWrite _pending;

        public async UniTask DebounceSave<TValue>(BasePathType pathType, string path, TValue value,
            float delay = 0.5f, CancellationToken token = default)
        {
            var pending = new PendingWrite();
            pending.Write = () =>
            {
                if (GameSavesSuppressed && path == FileNames.SettingsFileName) return;
                SaveBlocking(pathType, path, value);
            };
            _pending = pending;

            try
            {
                await UniTask.WaitForSeconds(delay, cancellationToken: token);
                if (_pending == pending) _pending = null;
                if (pending.Flushed) return;

                debounceSharedTokenSource.Cancel();
                debounceSharedTokenSource = new CancellationTokenSource();

                await Save(pathType, path, value, debounceSharedTokenSource.Token);
            }
            catch (OperationCanceledException)
            {
                if (_pending == pending) _pending = null;
            }
        }

        /// <summary> Writes the newest debounced save now, on the calling thread, if one is still
        /// waiting out its delay. For focus loss and quitting only. </summary>
        public void FlushPendingBlocking()
        {
            var pending = _pending;
            _pending = null;
            if (pending == null || pending.Flushed) return;

            pending.Flushed = true;
            pending.Write();
        }
    }
}