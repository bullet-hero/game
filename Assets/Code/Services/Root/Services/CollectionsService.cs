using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models.Collections;
using BH.Core.Models.Levels;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Utils;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Services.Archive;
using BH.SDK.Services.Collections;
using BH.SDK.Services.Content;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;

namespace BH.Services.Root.Services
{
    /// <summary> The collection sources a build composed, in browser order. Its own type rather than a
    /// bare IReadOnlyList, for the reason LevelsExplorer.Sources states: VContainer answers a list
    /// request with "every T registered in this scope", which a child scope gets wrong. </summary>
    public sealed class CollectionSources
    {
        /// <summary> Every source, the writable one first. </summary>
        public IReadOnlyList<ICollectionSource> All { get; }

        /// <summary> Built from its list. </summary>
        public CollectionSources(IReadOnlyList<ICollectionSource> all) => All = all;
    }

    /// <summary> One collection as the game lists it: where it is, who offered it, what it holds. </summary>
    public sealed class CollectionEntry
    {
        /// <summary> Id of the source that offered it. </summary>
        public string SourceId { get; }

        /// <summary> Its folder. </summary>
        public DirectoryInfo Directory { get; }

        /// <summary> Whether the source vouches for it. </summary>
        public LevelSourceConfidence Confidence { get; }

        /// <summary> Whether the game may edit or delete it. </summary>
        public bool IsWritable { get; }

        /// <summary> What was read; null when the folder could not be read as a collection. </summary>
        public CollectionContent Content { get; internal set; }

        /// <summary> How the read ended. </summary>
        public CollectionReadResult Result { get; internal set; }

        /// <summary> Built from its parts. </summary>
        public CollectionEntry(string sourceId, DirectoryInfo directory, LevelSourceConfidence confidence,
            bool isWritable)
        {
            SourceId = sourceId;
            Directory = directory;
            Confidence = confidence;
            IsWritable = isWritable;
        }
    }

    // EVERY COLLECTION THE GAME CAN SEE, read once per scan. It is the collection counterpart of
    // LevelsExplorer + LevelsCache folded into one, as the library services are, because nothing here
    // has a "currently open" special case: a collection is read whole (a manifest and a few envelope
    // files) and kept in memory until the next scan.
    //
    // ITS OWN SerializationService, never the shared one. The shared instance caches one JsonSerializer
    // per format, which is not thread-safe, and FileLoaderService guards its uses with a lock this
    // service cannot take - so this one owns an instance nobody else touches, and every call on it is
    // sequential.
    //
    // THE BUSY SLOT IS THE CALLER'S. Every writing method here is reached from a button, a shortcut or
    // the command palette, and the view is what holds BusyGateService's handle across the await - the
    // same arrangement as the library services' Save/Delete.

    /// <summary> Lists, creates, edits, archives and deletes resource collections. </summary>
    public sealed class CollectionsService : IDisposable
    {
        private readonly CollectionSources _sources;
        private readonly SerializationService _serialization = new();

        private readonly List<CollectionEntry> _entries = new();
        private readonly Subject<Unit> _entriesUpdated = new();
        private bool _fetched;

        public CollectionsService(CollectionSources sources)
        {
            _sources = sources;
        }

        /// <summary> The sources walked by <see cref="Fetch"/>. </summary>
        public IReadOnlyList<ICollectionSource> Sources => _sources.All;

        /// <summary> Every collection found by the last scan, readable or not. </summary>
        public IReadOnlyList<CollectionEntry> Entries => _entries;

        /// <summary> Fires after every scan and every change. </summary>
        public IObservable<Unit> EntriesUpdated => _entriesUpdated;

        /// <summary> The serializer every collection read and write here goes through. </summary>
        public SerializationService Serialization => _serialization;

        /// <summary> The player's own collections folder source. </summary>
        public DirectoryCollectionSource Writable
        {
            get
            {
                foreach (var source in _sources.All)
                    if (source.IsWritable && source is DirectoryCollectionSource directory)
                        return directory;
                return null;
            }
        }

        /// <summary> Reads every source once per session, for a caller that needs the contents. </summary>
        public UniTask EnsureFetched(CancellationToken token = default)
            => _fetched ? UniTask.CompletedTask : Fetch(token);

        /// <summary> Walks every source and reads every collection it offers. </summary>
        public async UniTask Fetch(CancellationToken token = default)
        {
            var found = new List<CollectionSourceEntry>();
            foreach (var source in _sources.All)
            {
                try
                {
                    await source.CollectAsync(found, token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception exception)
                {
                    // One source failing - an unreadable folder, a Steam hiccup - costs that source.
                    BHLogger.LogWarning<CollectionsService>($"Collection source '{source.Id}' failed: {exception.Message}");
                }
            }

            var writable = new HashSet<string>();
            foreach (var source in _sources.All)
                if (source.IsWritable)
                    writable.Add(source.Id);

            _entries.Clear();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in found)
            {
                if (token.IsCancellationRequested) return;
                if (!seen.Add(item.Directory.FullName)) continue;

                var entry = new CollectionEntry(item.SourceId, item.Directory, item.Confidence,
                    writable.Contains(item.SourceId));
                await ReadInto(entry, token);
                _entries.Add(entry);
            }

            _fetched = true;
            _entriesUpdated.OnNext(Unit.Default);
        }

        /// <summary> Creates an empty collection in the player's own folder and lists it. The caller
        /// holds the busy slot. </summary>
        public async UniTask<CollectionEntry> Create(string name, CancellationToken token = default)
        {
            var root = Writable?.Root ?? PathUtils.GetCollectionsDirectoryInfo();
            var content = CollectionContent.CreateEmpty(null, SerializationType.Json);
            content.Manifest.Name = new BH.SDK.Models.Values.StringValue(name ?? string.Empty);

            var directory = new DirectoryInfo(Path.Combine(root.FullName, FolderName(content.Manifest.CollectionId)));
            directory.Create();

            var store = new DirectoryContentStore(directory);
            await CollectionWriter.WriteAsync(store, content, null, _serialization, content.Format, token);

            var entry = new CollectionEntry(Writable?.Id ?? CollectionSourceIds.Local, directory,
                LevelSourceConfidence.Confirmed, isWritable: true);
            await ReadInto(entry, token);
            _entries.Add(entry);
            _entriesUpdated.OnNext(Unit.Default);
            return entry;
        }

        /// <summary> Writes an entry's content back to its folder - manifest edits, added or removed
        /// resources. Media the caller hands over are copied in first. The caller holds the busy slot. </summary>
        public async UniTask Save(CollectionEntry entry, IReadOnlyList<ArchiveEntrySource> media = null,
            CancellationToken token = default)
        {
            RequireWritable(entry);

            var store = new DirectoryContentStore(entry.Directory);
            await CollectionWriter.WriteAsync(store, entry.Content, media, _serialization, entry.Content.Format, token);
            await ReadInto(entry, token);
            _entriesUpdated.OnNext(Unit.Default);
        }

        /// <summary> Deletes a collection folder. Only the player's own. The caller holds the busy slot. </summary>
        public void Delete(CollectionEntry entry)
        {
            RequireWritable(entry);

            if (entry.Directory.Exists) entry.Directory.Delete(recursive: true);
            _entries.Remove(entry);
            _entriesUpdated.OnNext(Unit.Default);
        }

        /// <summary> How an archive import ended. </summary>
        public enum ImportOutcome
        {
            /// <summary> Imported and listed. </summary>
            Imported = 0,

            /// <summary> A collection with this id is already in the player's folder. </summary>
            AlreadyExists = 1,

            /// <summary> Not an archive of a collection this build can read - the archive result says why. </summary>
            Refused = 2,
        }

        /// <summary> Unpacks an archive into the player's own folder, under the id its manifest carries.
        /// An existing collection with that id is replaced only when asked. The caller holds the busy
        /// slot. </summary>
        public async UniTask<(ImportOutcome Outcome, CollectionArchiveResult Result, CollectionEntry Entry)>
            ImportArchive(Stream archive, bool replaceExisting, char[] passphrase = null,
                CancellationToken token = default)
        {
            var memory = new MemoryContentStore("collection archive", ArchiveLimits.Default.MaxTotalBytes);
            var (result, content) = await CollectionArchive.UnpackAsync(archive, memory, _serialization, passphrase,
                token: token);
            if (result != CollectionArchiveResult.Ok) return (ImportOutcome.Refused, result, null);

            var root = Writable?.Root ?? PathUtils.GetCollectionsDirectoryInfo();
            var directory = new DirectoryInfo(Path.Combine(root.FullName, FolderName(content.Manifest.CollectionId)));

            if (directory.Exists)
            {
                if (!replaceExisting) return (ImportOutcome.AlreadyExists, result, null);

                directory.Delete(recursive: true);
                _entries.RemoveAll(existing => string.Equals(existing.Directory.FullName, directory.FullName,
                    StringComparison.OrdinalIgnoreCase));
            }

            directory.Create();
            await CollectionArchive.CopyAsync(memory, new DirectoryContentStore(directory), token);

            var entry = new CollectionEntry(Writable?.Id ?? CollectionSourceIds.Local, directory,
                LevelSourceConfidence.Confirmed, isWritable: true);
            await ReadInto(entry, token);
            _entries.Add(entry);
            _entriesUpdated.OnNext(Unit.Default);
            return (ImportOutcome.Imported, result, entry);
        }

        /// <summary> Packs any readable collection - the player's own or a subscribed one - into an
        /// archive. </summary>
        public UniTask ExportArchive(CollectionEntry entry, Stream destination, ArchiveFormat format,
            ArchiveProtection protection = ArchiveProtection.None, char[] passphrase = null,
            CancellationToken token = default)
        {
            if (entry == null) throw new ArgumentNullException(nameof(entry));
            return CollectionArchive.PackAsync(new DirectoryContentStore(entry.Directory), destination, format,
                protection, passphrase, token).AsUniTask();
        }

        // COPYING INTO A COLLECTION, from anywhere that holds resources: the open level, the personal
        // library, another collection. The export planner decides the closure, the collection-local ids
        // and the media names; what is left here is where the bytes come FROM - a LevelPath source is a
        // file of the source's own store, an AbsolutePath one is a file anywhere on this device - and
        // the rewrite of the target.

        /// <summary> Copies <paramref name="selection"/> and everything it needs from the source into a
        /// collection of the player's own, credits included, and rewrites that collection. The caller
        /// holds the busy slot. </summary>
        public async UniTask<CollectionExportResult> CopyInto(CollectionEntry target, LevelResources source,
            List<ResourceMeta> sourceCredits, IContentStore sourceStore, IEnumerable<ResourceRef> selection,
            CancellationToken token = default)
        {
            RequireWritable(target);

            var meta = new LevelMeta { ResourcesMeta = sourceCredits ?? new List<ResourceMeta>() };
            var result = CollectionExportPlanner.Export(source, meta, selection, target.Content);
            await Save(target, MediaSources(result.Files, sourceStore), token);
            return result;
        }

        // A SINGLE RESOURCE LEAVES THE DEVICE AS A COLLECTION OF ONE, built in memory: the same planner a
        // copy into a collection runs, so the archive carries the resource's closure and its credits, and
        // the reader on the other end is the ordinary collection import - no second format for "one theme".

        /// <summary> Builds, in memory only, a collection holding <paramref name="selection"/> and everything
        /// it needs. Its manifest takes <paramref name="name"/>, and the license and authors of
        /// <paramref name="owner"/> when the selection came from a collection. </summary>
        public async UniTask<CollectionContent> BuildSelection(string name, SDK.Models.Collections.ResourceCollection owner,
            LevelResources source, List<ResourceMeta> sourceCredits, IContentStore sourceStore,
            IEnumerable<ResourceRef> selection, CancellationToken token = default)
        {
            var store = new MemoryContentStore("selection");
            var content = CollectionContent.CreateEmpty(store, SerializationType.Json);
            content.Manifest.Name = new SDK.Models.Values.StringValue(name ?? string.Empty);
            if (owner != null)
            {
                content.Manifest.License = owner.License;
                content.Manifest.Authors = new List<SDK.Models.Meta.Author>(owner.Authors);
            }

            var meta = new LevelMeta { ResourcesMeta = sourceCredits ?? new List<ResourceMeta>() };
            var result = CollectionExportPlanner.Export(source, meta, selection, content);
            await CollectionWriter.WriteAsync(store, content, MediaSources(result.Files, sourceStore), _serialization,
                content.Format, token);
            return content;
        }

        /// <summary> Packs a collection held in any store - a folder, or one <see cref="BuildSelection"/> made. </summary>
        public UniTask PackArchive(CollectionContent content, Stream destination, ArchiveFormat format,
            ArchiveProtection protection = ArchiveProtection.None, char[] passphrase = null,
            CancellationToken token = default)
        {
            if (content?.Store == null) throw new ArgumentNullException(nameof(content));
            return CollectionArchive.PackAsync(content.Store, destination, format, protection, passphrase, token)
                .AsUniTask();
        }

        /// <summary> Where each exported file's bytes are read from. A LevelPath source the store cannot
        /// open, or a URL, is left out - the manifest still names it, and the collection reports it missing. </summary>
        public static List<ArchiveEntrySource> MediaSources(IEnumerable<ExportFile> files, IContentStore sourceStore)
        {
            var media = new List<ArchiveEntrySource>();
            foreach (var file in files)
            {
                switch (file.Source.UriType)
                {
                    case ResourceUriType.LevelPath when sourceStore != null && ContentPath.IsValid(file.Source.Uri):
                        media.Add(ArchiveEntrySource.FromStore(file.DestinationPath, sourceStore, file.Source.Uri));
                        break;

                    case ResourceUriType.AbsolutePath when File.Exists(file.Source.Uri):
                        var path = file.Source.Uri;
                        media.Add(ArchiveEntrySource.FromOpener(file.DestinationPath,
                            _ => new System.Threading.Tasks.ValueTask<Stream>(File.OpenRead(path)),
                            _ => new System.Threading.Tasks.ValueTask<long>(new FileInfo(path).Length)));
                        break;
                }
            }

            return media;
        }

        // A FILE FROM THIS DEVICE, straight into a collection - the one way a texture, a font or a track
        // reaches one without passing through a level first. The bytes are handed in rather than a
        // path, because on Android the picked "path" is a SAF uri only PickedLocationStores can open.
        // Bytes the collection already holds under the same kind are not added twice: the existing
        // entry is the answer, which is also what an import into a level does (MediaFingerprints).

        /// <summary> Adds a texture, font or audio file to a collection of the player's own, under a
        /// fresh id and a free name in media/. Returns that entry, and whether it was new - false
        /// when the collection already held these very bytes. The caller holds the busy slot. </summary>
        public async UniTask<(ResourceRef Reference, bool Added)> AddMedia(CollectionEntry target, ResourceType type,
            string fileName, byte[] bytes, CancellationToken token = default)
        {
            RequireWritable(target);
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));

            var content = target.Content;
            var resources = content.Resources;
            var digest = ContentHashUtils.Sha256(bytes);
            foreach (var pair in await MediaFingerprints.ComputeAsync(resources, content.Store, token))
                if (pair.Key.Type == type && ContentHashUtils.Matches(pair.Value, digest))
                    return (pair.Key, false);

            var takenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var path in await content.Store.ListAsync(string.Empty, token))
                takenNames.Add(Path.GetFileName(path));

            var name = ResourceNaming.UniqueFileName(Path.GetFileName(fileName), takenNames);
            var mediaPath = FileNames.MediaDirectory + ContentPath.Separator + name;
            var sources = new List<ResourceKey> { new(ResourceUriType.LevelPath, mediaPath) };

            ResourceRef reference;
            switch (type)
            {
                case ResourceType.Texture:
                    var textureId = new TextureResourceId(ResourceNaming.NextUserId(Ids(resources.Textures.Keys, id => id.value)));
                    resources.Textures[textureId] = new TextureResource(textureId, sources);
                    reference = ResourceRef.Of(textureId);
                    break;
                case ResourceType.Font:
                    var fontId = new FontResourceId(ResourceNaming.NextUserId(Ids(resources.Fonts.Keys, id => id.value)));
                    resources.Fonts[fontId] = new FontResource(fontId, sources);
                    reference = ResourceRef.Of(fontId);
                    break;
                case ResourceType.Audio:
                    var audioId = new AudioResourceId(ResourceNaming.NextUserId(Ids(resources.Audios.Keys, id => id.value)));
                    resources.Audios[audioId] = new AudioResource(audioId, sources);
                    reference = ResourceRef.Of(audioId);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(type), type, "Only file kinds live in media/.");
            }

            await Save(target, new[] { ArchiveEntrySource.FromBytes(mediaPath, bytes) }, token);
            return (reference, true);
        }

        private static HashSet<int> Ids<T>(IEnumerable<T> ids, Func<T, int> value)
        {
            var set = new HashSet<int>();
            foreach (var id in ids) set.Add(value(id));
            return set;
        }

        /// <summary> The collection with this id, from any source, or null. </summary>
        public CollectionEntry Find(CollectionId id)
        {
            foreach (var entry in _entries)
                if (entry.Content != null && entry.Content.Manifest.CollectionId == id)
                    return entry;
            return null;
        }

        public void Dispose() => _entriesUpdated.Dispose();

        /// <summary> The folder a collection lives in: its id, which is also its Workshop `bhid`. </summary>
        public static string FolderName(CollectionId id) => id.value.ToString("D");

        private async UniTask ReadInto(CollectionEntry entry, CancellationToken token)
        {
            try
            {
                var outcome = await CollectionReader.ReadAsync(new DirectoryContentStore(entry.Directory),
                    _serialization, token);
                entry.Result = outcome.Result;
                entry.Content = outcome.Content;

                if (outcome.IsOk)
                    foreach (var skipped in outcome.Content.Skipped)
                        BHLogger.LogWarning<CollectionsService>(
                            $"Skipping {skipped.Path} in {entry.Directory.FullName}: {skipped.Problem}");
                else
                    BHLogger.LogWarning<CollectionsService>(
                        $"Collection at {entry.Directory.FullName} was not read: {outcome.Result}");
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                entry.Result = CollectionReadResult.Damaged;
                entry.Content = null;
                BHLogger.LogWarning<CollectionsService>($"Collection at {entry.Directory.FullName}: {exception.Message}");
            }
        }

        private static void RequireWritable(CollectionEntry entry)
        {
            if (entry == null) throw new ArgumentNullException(nameof(entry));
            if (!entry.IsWritable)
                throw new InvalidOperationException($"Collection at {entry.Directory.FullName} is read-only.");
            if (entry.Content == null)
                throw new InvalidOperationException($"Collection at {entry.Directory.FullName} was not read.");
        }
    }
}
