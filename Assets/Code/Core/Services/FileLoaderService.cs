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
        // Serialization runs on the pool under one static plain lock (the shared JsonSerializer is not
        // thread-safe); never a SemaphoreSlim across an await. Why: Docs/Architecture/FILE_IO.md
        private static readonly object SerializerGate = new();

        /// <summary> Suffix of the buffer a write lands in before it is renamed over the document. </summary>
        private const string TemporarySuffix = ".tmp";

        /// <summary> Suffix the replaced document is renamed to by the fallback commit, beside its
        /// temporary and under the same tag. </summary>
        private const string AsideSuffix = ".old";

        // File.WriteAllText's own encoding, spelled out because this class writes bytes now: the
        // default emits no BOM, and a settings.json that gained one would be a different file to
        // everything that has ever read it.
        private static readonly System.Text.UTF8Encoding Utf8NoBom = new(false);

        private readonly SerializationService _serializationService;

        // The player's fetch timeout, live: a shipped level is a web read and the 3 s default truncates it
        // (a truncated read is a level that is not there).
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

        // BUFFERED: settings.json is rewritten per slider drag; it is atomic, so a crash cannot truncate it.

        // The settings half of SuppressGameSaves is gated here: every settings write converges on this
        // method. GameSavesService (Services.Shared) pushes its answer down into the flag.

        /// <summary> True while the game must write none of its own saves. Checked here for
        /// <c>settings.json</c> and by the statistics store for its files; set by GameSavesService. </summary>
        public bool GameSavesSuppressed { get; set; }

        // WHAT THE PLAYER SEES OF A SETTINGS WRITE: Services.Root's SaveIndicatorView flashes an icon
        // on it. Raised on the main thread after the file is on disk, never for a write the
        // suppression skipped - the icon claims the change survived, so it must only answer one that did.

        /// <summary> Raised on the main thread each time <c>settings.json</c> was written. </summary>
        public event Action SettingsWritten;

        /// <summary> Raised after every document <see cref="Save{TValue}"/>,
        /// <see cref="SaveBlocking{TValue}"/> or <see cref="SaveAtomic{TValue}"/> committed, with the path
        /// as the caller passed it. Never for a write that was skipped or failed. </summary>
        public event Action<BasePathType, string> DocumentWritten;

        private void NotifyWritten(BasePathType pathType, string path)
        {
            if (path == FileNames.SettingsFileName) SettingsWritten?.Invoke();
            DocumentWritten?.Invoke(pathType, path);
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
            NotifyWritten(pathType, path);
        }

        // Synchronous ONLY for Application.quitting, where an awaited write never resumes; still atomic.
        // Why: Docs/Architecture/FILE_IO.md

        /// <summary> Writes a document immediately, atomically, on the calling thread. </summary>
        public void SaveBlocking<TValue>(BasePathType pathType, string path, TValue value)
        {
            var uri = PathUtils.GetPath(pathType, path);

            try
            {
                var text = _serializationService.SerializeData(value);
                WriteAtomic(uri, text, WriteDurability.Flushed);
                BHLogger.Log($"Save {typeof(TValue).Name} at {uri}", null, nameof(FileLoaderService));
                NotifyWritten(pathType, path);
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
            NotifyWritten(pathType, path);
        }

        // The ONE write primitive: atomic against a dying process, durable per WriteDurability. The random
        // tag in the temporary's name, the orphan sweep on read and the one-writer contract:
        // Docs/Architecture/FILE_IO.md
        private static void WriteAtomic(string uri, string text, WriteDurability durability)
            => WriteAtomic(uri, Utf8NoBom.GetBytes(text), durability);

        /// <summary> The same atomic write, for a small document that does not go through
        /// <see cref="SerializationService"/> (<c>local.json</c>). Throws when the write did not land. </summary>
        public static void WriteTextAtomic(string path, string text,
            WriteDurability durability = WriteDurability.Buffered)
            => WriteAtomic(path, text, durability);

        /// <summary> The same atomic write for bytes that are already final (a file copied verbatim).
        /// Throws when the write did not land. </summary>
        public static void WriteBytesAtomic(string path, byte[] bytes,
            WriteDurability durability = WriteDurability.Buffered)
            => WriteAtomic(path, bytes, durability);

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

        // Two tiers: File.Replace (atomic), then three renames only where Replace refused. The aside is
        // created only once the temporary is complete, so a crash between renames is recoverable on read
        // (RecoverInterruptedCommits). File.Move(src, dst, overwrite) is not in .NET Standard 2.1.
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

            var aside = temporary.Substring(0, temporary.Length - TemporarySuffix.Length) + AsideSuffix;
            File.Move(uri, aside);

            try
            {
                File.Move(temporary, uri);
            }
            catch
            {
                // Put the document back: the caller deletes the temporary and reports the write as failed.
                File.Move(aside, uri);
                throw;
            }

            TryDelete(aside);
        }

        // A fallback commit cut between its renames: no document, an aside, and (after the first rename) a
        // temporary under the same tag that is known complete. Finish it, or put the aside back; an aside
        // beside a document is a finished commit's leftover.
        private static void RecoverInterruptedCommits(string directory, string baseName)
        {
            string[] found;
            try
            {
                found = Directory.GetFiles(directory, baseName + ".*" + AsideSuffix);
            }
            catch (Exception)
            {
                return;
            }

            foreach (var aside in found)
            {
                if (!aside.EndsWith(AsideSuffix, StringComparison.Ordinal)) continue;

                // `<document>.<tag>.old` - the tag is the temporary's, the document is what precedes it.
                var tagged = aside.Substring(0, aside.Length - AsideSuffix.Length);
                var tagStart = tagged.LastIndexOf('.');
                if (tagStart <= 0) continue;

                var document = tagged.Substring(0, tagStart);
                if (File.Exists(document))
                {
                    TryDelete(aside);
                    continue;
                }

                var temporary = tagged + TemporarySuffix;
                var source = File.Exists(temporary) ? temporary : aside;
                try
                {
                    File.Move(source, document);
                }
                catch (Exception e)
                {
                    BHLogger.LogError(
                        $"Can't recover {Path.GetFileName(document)} from an interrupted write ({e})",
                        null, nameof(FileLoaderService));
                    continue;
                }

                if (source == temporary) TryDelete(aside);
                BHLogger.LogWarning($"Recovered {Path.GetFileName(document)} from an interrupted write " +
                                    $"({(source == temporary ? "the new version" : "the previous version")})",
                    null, nameof(FileLoaderService));
            }
        }

        // The buffer of a write that never finished. Named by the DOCUMENT rather than by extension,
        // so one call covers every format a base name can be written in - `level.*.tmp` finds the
        // leftovers of a .json write and of a .blob one alike, and of the encrypted twin of either.
        private static void SweepTemporaries(string directory, string baseName)
        {
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return;

            // First, or the sweep below deletes the one temporary that is known complete.
            RecoverInterruptedCommits(directory, baseName);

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

        // Envelope read/write: versioned and format-agnostic, for anything needing Blob support or migration.
        // TValue must carry [ModelGeneration].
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

        // The same envelope where there is no directory (Android StreamingAssets): the FORMAT is an input,
        // which is what makes the extension probe unnecessary. No protected twin: the baker refuses one.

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

        // Serialize and write are split because one payload can reach two files (autosave: backups/ and
        // the level's folder).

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

        // The passphrase decides which file is written. Encryption binds plaintext to the written name,
        // so unlike the payload it cannot be shared. `label` names the model in the log line only.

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

            // FLUSHED: a lost level write is authoring nobody can reproduce. The sweep rides on the pool
            // thread and runs after the write, never before.
            await UniTask.RunOnThreadPool(() =>
            {
                WriteAtomic(fileName, bytes, WriteDurability.Flushed);
                DeleteOtherFormats(directory, baseFileName, written);
            }, cancellationToken: token);

            BHLogger.Log($"Save {label ?? "envelope"} at {fileName}", null, nameof(FileLoaderService));
        }

        #region Protected documents

        // Only a LEVEL document is encrypted (library files must stay listable). The encrypted twin wins
        // when both exist; a wrong passphrase is a result, not an exception. FILE_IO.md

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

        // The serializer is resolved on the CALLING thread: resolving writes SerializationService's cache.

        /// <summary> Deserializes an envelope's payload off the main thread. </summary>
        private async UniTask<TValue> DeserializePayload<TValue>(byte[] bytes, SerializationType format,
            CancellationToken token, SerializationReport report = null)
        {
            var serializer = _serializationService.GetDataSerializer(format);

            // No read observer: it made levels over a megabyte deserialize EMPTY (LOADING_HISTORY.md, 9).
            // The collector is opened inside the delegate: an ambient value set before an await is lost.
            return await UniTask.RunOnThreadPool(() =>
            {
                using (report == null ? null : SerializationReport.Begin(report))
                {
                    lock (SerializerGate)
                        return serializer.DeserializeEnvelope(bytes, typeof(TValue)).GetPayload<TValue>();
                }
            }, cancellationToken: token);
        }

        // A level is written WITHOUT its prefab copies (rebuilt on read); decided here because every
        // envelope write funnels through this method, backups included.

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

        // One (directory, base name) = exactly ONE file; runs after the write. Sweeps FILES, so the
        // encrypted twin of every format goes too. Why: Docs/Architecture/FILE_IO.md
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

        // A debounced write may not outlive the process: the newest pending one is flushed on focus loss
        // and quit (FlushPendingBlocking), and a flushed write is marked so the debounce skips its own.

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