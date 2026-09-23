using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Versions;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;

namespace BH.Services.Root.Services
{
    /// <summary>
    /// Device-wide (not per-level) shared library of reusable Prefabs, backed by
    /// PersistentData/resources/prefabs/&lt;PrefabId&gt;.json|bson - same shape as ThemeLibraryService,
    /// see its own doc comment. Unlike Theme/Effect/Collider there is no game-defined preset tier for
    /// Prefab (see PrefabId's own doc comment - "prefabs are always per-level authored data"), so
    /// this device library is the only cross-level sharing mechanism a Prefab has.
    /// </summary>
    public class PrefabLibraryService
    {
        private readonly FileLoaderService _fileLoader;

        private readonly Dictionary<PrefabId, Prefab> _byId = new();
        public IReadOnlyDictionary<PrefabId, Prefab> Prefabs => _byId;

        private readonly List<Prefab> _list = new();
        public List<Prefab> List => _list;

        private readonly Subject<Unit> _entriesUpdated = new();
        public IObservable<Unit> EntriesUpdated => _entriesUpdated;

        // Set only where Fetch RAN TO ITS END: a cancelled read leaves the dictionary holding
        // whichever files it got through, and calling that "fetched" would serve a truncated library
        // for the rest of the session with nothing to say so.
        private bool _fetched;

        public PrefabLibraryService(FileLoaderService fileLoader)
        {
            _fileLoader = fileLoader;
        }

        /// <summary> Reads the library once per session, for a caller that needs its contents rather
        /// than a refresh - the search index, which cannot scan the disk on every rebuild. </summary>
        public UniTask EnsureFetched(CancellationToken token = default)
            => _fetched ? UniTask.CompletedTask : Fetch(token);

        public async UniTask Fetch(CancellationToken token = default)
        {
            _byId.Clear();
            _list.Clear();
            _entriesUpdated.OnNext(Unit.Default);

            var directory = PathUtils.GetPrefabsDirectoryInfo();
            if (!directory.Exists)
            {
                directory.Create();
                _fetched = true;
                return;
            }

            foreach (var file in directory.EnumerateFiles())
            {
                if (!SerializationTypeExtensions.TryFromFileExtension(file.Extension, out _)) continue;

                var baseFileName = Path.GetFileNameWithoutExtension(file.Name);

                PrefabId prefabId;
                try
                {
                    prefabId = new PrefabId(baseFileName);
                }
                catch (FormatException)
                {
                    BHLogger.LogWarning($"Skipping non-guid prefab library file: {file.Name}", null,
                        nameof(PrefabLibraryService));
                    continue;
                }

                if (_byId.ContainsKey(prefabId)) continue;

                // A NEWER FILE IS LEFT OUT, not listed and not degraded: older and current ones are shown,
                // and one this build cannot read is the player's to update for, not a modal per file.
                Prefab prefab;
                try
                {
                    (prefab, _) = await _fileLoader.LoadEnvelope<Prefab>(directory, baseFileName, token);
                }
                catch (NewerGenerationException e)
                {
                    BHLogger.LogWarning($"Skipping {file.Name}: {e.Message}", null, nameof(PrefabLibraryService));
                    continue;
                }
                if (prefab == null) continue;

                _byId[prefabId] = prefab;
                _list.Add(prefab);
                _entriesUpdated.OnNext(Unit.Default);
            }

            _fetched = true;
        }

        /// <summary> Writes a prefab to the device library. Throws if a file for this PrefabId already exists - no silent overwrite. </summary>
        public async UniTask SavePrefab(Prefab prefab, SerializationType format, CancellationToken token = default)
        {
            var directory = PathUtils.GetPrefabsDirectoryInfo();
            if (!directory.Exists) directory.Create();

            if (PathUtils.FindDataFile(directory, prefab.PrefabId.value.ToString()) != null)
                throw new InvalidOperationException($"A prefab library file for {prefab.PrefabId} already exists.");

            await _fileLoader.SaveEnvelope(directory, prefab.PrefabId.value.ToString(), prefab, format, token);

            _byId[prefab.PrefabId] = prefab;
            _list.Add(prefab);
            _entriesUpdated.OnNext(Unit.Default);
        }

        /// <summary> Deletes a prefab's file from the device library, if present. No-op if it's already gone. </summary>
        public void DeletePrefab(PrefabId prefabId)
        {
            var directory = PathUtils.GetPrefabsDirectoryInfo();
            var resolved = PathUtils.FindDataFile(directory, prefabId.value.ToString());
            resolved?.File.Delete();

            if (_byId.Remove(prefabId, out var prefab))
                _list.Remove(prefab);
            _entriesUpdated.OnNext(Unit.Default);
        }
    }
}