using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models.Collections;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Resources;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Versions;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;

namespace BH.Services.Root.Services
{
    /// <summary> One library entry: the model, and where it lives. </summary>
    public sealed class LibraryEntry<TModel> where TModel : class
    {
        /// <summary> The resource. </summary>
        public TModel Model { get; }

        /// <summary> <see cref="CollectionSourceIds.Library"/> for the personal library, otherwise the
        /// id of the source that offered its collection. </summary>
        public string RootId { get; }

        /// <summary> The collection holding it, or null for the personal library. </summary>
        public CollectionEntry Collection { get; }

        /// <summary> Whether it may be deleted: the personal library, or a collection of the player's own. </summary>
        public bool IsWritable => Collection == null || Collection.IsWritable;

        /// <summary> Built from its parts. </summary>
        public LibraryEntry(TModel model, string rootId, CollectionEntry collection)
        {
            Model = model;
            RootId = rootId;
            Collection = collection;
        }
    }

    // ONE LIBRARY, FOUR KINDS, SEVERAL ROOTS. Prefabs, themes, shapes and effects each had a service of
    // their own that was the same class four times over - one writable folder, read file by file - and
    // collections made them multi-root: the personal library under resources/<kind>/ is still the one
    // place `Save` writes to, and every readable collection contributes its own entries of that kind,
    // read by CollectionsService and never re-read here.
    //
    // THE SAME ID MAY BE OFFERED TWICE - a template the player saved and a collection that ships it -
    // so an entry is identified by the pair (where, id), and `ById` is a convenience that keeps the
    // FIRST entry per id, the personal library winning. That is what the level editor's id lookups
    // and the search index want; a browser lists every entry.
    //
    // A NEWER FILE IS LEFT OUT, and so is one whose payload disagrees with its own name: the player's
    // files are the player's to update or rename, not a modal per file.

    /// <summary> A device-wide library of one data-resource kind, over the personal library and every
    /// collection. </summary>
    public abstract class ResourceLibrary<TId, TModel> : IDisposable where TModel : class
    {
        private readonly FileLoaderService _fileLoader;
        private readonly CollectionsService _collections;

        private readonly List<LibraryEntry<TModel>> _personal = new();
        private readonly List<LibraryEntry<TModel>> _entries = new();
        private readonly Dictionary<TId, TModel> _byId = new();
        private readonly Subject<Unit> _entriesUpdated = new();
        private readonly IDisposable _collectionsSubscription;

        // Set only where Fetch RAN TO ITS END: a cancelled read leaves the personal half holding
        // whichever files it got through, and calling that "fetched" would serve a truncated library
        // for the rest of the session with nothing to say so.
        private bool _fetched;

        protected ResourceLibrary(FileLoaderService fileLoader, CollectionsService collections)
        {
            _fileLoader = fileLoader;
            _collections = collections;
            _collectionsSubscription = collections.EntriesUpdated.Subscribe(_ => Rebuild());
        }

        /// <summary> Every entry: the personal library first, then each collection in source order. </summary>
        public IReadOnlyList<LibraryEntry<TModel>> Entries => _entries;

        /// <summary> The first entry per id, the personal library winning. </summary>
        public IReadOnlyDictionary<TId, TModel> ById => _byId;

        /// <summary> Fires after every change to <see cref="Entries"/>. </summary>
        public IObservable<Unit> EntriesUpdated => _entriesUpdated;

        /// <summary> The collections this library reads, for a caller that has to write one. </summary>
        public CollectionsService Collections => _collections;

        /// <summary> resources/&lt;kind&gt;/. </summary>
        protected abstract DirectoryInfo Directory { get; }

        /// <summary> The personal library's folder for this kind, for a caller that reveals it. </summary>
        public DirectoryInfo Folder => Directory;

        /// <summary> The model's own id. </summary>
        protected abstract TId IdOf(TModel model);

        /// <summary> The id a library file name spells. </summary>
        protected abstract bool TryParseId(string baseFileName, out TId id);

        /// <summary> This kind's dictionary in a set of resources. </summary>
        protected abstract Dictionary<TId, TModel> KindOf(LevelResources resources);

        /// <summary> The entry for this id, preferring the personal library; null when none. </summary>
        public LibraryEntry<TModel> Find(TId id)
        {
            foreach (var entry in _entries)
                if (EqualityComparer<TId>.Default.Equals(IdOf(entry.Model), id))
                    return entry;
            return null;
        }

        /// <summary> Reads the library once per session, for a caller that needs its contents rather
        /// than a refresh - the search index, which cannot scan the disk on every rebuild. </summary>
        public UniTask EnsureFetched(CancellationToken token = default)
            => _fetched ? UniTask.CompletedTask : Fetch(token);

        /// <summary> Re-reads the personal library, and the collections if they were never read. </summary>
        public async UniTask Fetch(CancellationToken token = default)
        {
            _personal.Clear();
            Rebuild();

            var directory = Directory;
            if (!directory.Exists)
            {
                directory.Create();
            }
            else
            {
                foreach (var file in directory.EnumerateFiles())
                {
                    if (!SerializationTypeExtensions.TryFromFileExtension(file.Extension, out _)) continue;

                    var baseFileName = Path.GetFileNameWithoutExtension(file.Name);
                    if (!TryParseId(baseFileName, out var id))
                    {
                        BHLogger.LogWarning($"Skipping non-guid library file: {file.Name}", null, GetType().Name);
                        continue;
                    }

                    TModel model;
                    try
                    {
                        (model, _) = await _fileLoader.LoadEnvelope<TModel>(directory, baseFileName, token);
                    }
                    catch (NewerGenerationException e)
                    {
                        BHLogger.LogWarning($"Skipping {file.Name}: {e.Message}", null, GetType().Name);
                        continue;
                    }
                    if (model == null) continue;

                    // The file name is what an entry is keyed by and the payload's id is what an import
                    // writes; a renamed file would make the two disagree, so it is left out like a newer one.
                    if (!EqualityComparer<TId>.Default.Equals(IdOf(model), id))
                    {
                        BHLogger.LogWarning($"Skipping {file.Name}: it holds {IdOf(model)}, not the id its name says.",
                            null, GetType().Name);
                        continue;
                    }

                    if (_personal.Exists(entry => EqualityComparer<TId>.Default.Equals(IdOf(entry.Model), id))) continue;

                    _personal.Add(new LibraryEntry<TModel>(model, CollectionSourceIds.Library, null));
                    Rebuild();
                }
            }

            await _collections.EnsureFetched(token);
            _fetched = true;
            Rebuild();
        }

        /// <summary> Writes a model to the personal library. Throws if a file for its id already
        /// exists - no silent overwrite. </summary>
        public async UniTask Save(TModel model, SerializationType format, CancellationToken token = default)
        {
            var directory = Directory;
            if (!directory.Exists) directory.Create();

            var name = FileNameOf(IdOf(model));
            if (PathUtils.FindDataFile(directory, name) != null)
                throw new InvalidOperationException($"A library file for {IdOf(model)} already exists.");

            await _fileLoader.SaveEnvelope(directory, name, model, format, token);

            _personal.Add(new LibraryEntry<TModel>(model, CollectionSourceIds.Library, null));
            Rebuild();
        }

        // AN EDIT IS WRITTEN WHERE THE ENTRY LIVES, unlike Save, which refuses to overwrite: Save is the
        // "export from a level" gesture, where an existing file means somebody else's resource under the
        // same id, while this is the Library's own editor writing back the entry it opened. A personal
        // file keeps the format it already has, so an edit never leaves a .json beside the old .blob.

        /// <summary> Writes an edited or new model where it belongs: over its file in the personal
        /// library when <paramref name="collection"/> is null, otherwise into that collection of the
        /// player's own. The caller holds the busy slot. </summary>
        public async UniTask Put(TModel model, CollectionEntry collection, SerializationType format,
            CancellationToken token = default)
        {
            if (model == null) throw new ArgumentNullException(nameof(model));
            var id = IdOf(model);

            if (collection == null)
            {
                var directory = Directory;
                if (!directory.Exists) directory.Create();

                var name = FileNameOf(id);
                var existing = PathUtils.FindDataFile(directory, name);
                await _fileLoader.SaveEnvelope(directory, name, model, existing?.Format ?? format, token);

                _personal.RemoveAll(entry => EqualityComparer<TId>.Default.Equals(IdOf(entry.Model), id));
                _personal.Add(new LibraryEntry<TModel>(model, CollectionSourceIds.Library, null));
                Rebuild();
                return;
            }

            if (!collection.IsWritable || collection.Content == null)
                throw new InvalidOperationException("Only a readable collection of the player's own can be written.");

            // The collection rewrite fires CollectionsService.EntriesUpdated, which rebuilds this list.
            KindOf(collection.Content.Resources)[id] = model;
            await _collections.Save(collection, token: token);
        }

        /// <summary> Removes an entry: its file from the personal library, or the resource from a
        /// collection of the player's own (which is then rewritten). The caller holds the busy slot. </summary>
        public async UniTask Delete(LibraryEntry<TModel> entry, CancellationToken token = default)
        {
            if (entry == null || !entry.IsWritable) return;

            var id = IdOf(entry.Model);
            if (entry.Collection == null)
            {
                PathUtils.FindDataFile(Directory, FileNameOf(id))?.File.Delete();
                _personal.Remove(entry);
                Rebuild();
                return;
            }

            // The collection rewrite fires CollectionsService.EntriesUpdated, which rebuilds this list.
            KindOf(entry.Collection.Content.Resources).Remove(id);
            await _collections.Save(entry.Collection, token: token);
        }

        public void Dispose()
        {
            _collectionsSubscription.Dispose();
            _entriesUpdated.Dispose();
        }

        /// <summary> The file name an id is stored under - its guid, as the device library always wrote it. </summary>
        protected virtual string FileNameOf(TId id) => id is BH.SDK.Models.Interfaces.Primitives.IPrimitiveGuid guid
            ? guid.Value.ToString()
            : id.ToString();

        private void Rebuild()
        {
            _entries.Clear();
            _byId.Clear();

            foreach (var entry in _personal) Add(entry);

            foreach (var collection in _collections.Entries)
            {
                if (collection.Content == null) continue;
                foreach (var model in KindOf(collection.Content.Resources).Values)
                    Add(new LibraryEntry<TModel>(model, collection.SourceId, collection));
            }

            _entriesUpdated.OnNext(Unit.Default);
        }

        private void Add(LibraryEntry<TModel> entry)
        {
            _entries.Add(entry);
            var id = IdOf(entry.Model);
            if (!_byId.ContainsKey(id)) _byId.Add(id, entry.Model);
        }
    }
}
