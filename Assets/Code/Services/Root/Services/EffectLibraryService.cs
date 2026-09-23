using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Versions;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;

namespace BH.Services.Root.Services
{
    /// <summary>
    /// Device-wide (not per-level) shared library of reusable Effects, backed by
    /// PersistentData/resources/effects/&lt;EffectId&gt;.json|bson - see ThemeLibraryService, same
    /// shape for the Effect side (including the incremental List/EntriesUpdated-per-item design).
    /// </summary>
    public class EffectLibraryService
    {
        private readonly FileLoaderService _fileLoader;

        private readonly Dictionary<EffectId, EffectData> _byId = new();
        public IReadOnlyDictionary<EffectId, EffectData> Effects => _byId;

        // Exposed as the concrete mutable List (same as LevelsCache.List) so a ListView can bind
        // itemsSource directly to it - UI Toolkit's ListView requires a non-generic IList, which
        // List<T> already implements.
        private readonly List<EffectData> _list = new();
        public List<EffectData> List => _list;

        private readonly Subject<Unit> _entriesUpdated = new();
        public IObservable<Unit> EntriesUpdated => _entriesUpdated;

        public EffectLibraryService(FileLoaderService fileLoader)
        {
            _fileLoader = fileLoader;
        }

        public async UniTask Fetch(CancellationToken token = default)
        {
            _byId.Clear();
            _list.Clear();
            _entriesUpdated.OnNext(Unit.Default);

            var directory = PathUtils.GetEffectsDirectoryInfo();
            if (!directory.Exists)
            {
                directory.Create();
                return;
            }

            foreach (var file in directory.EnumerateFiles())
            {
                if (!SerializationTypeExtensions.TryFromFileExtension(file.Extension, out _)) continue;

                var baseFileName = Path.GetFileNameWithoutExtension(file.Name);

                EffectId effectId;
                try
                {
                    effectId = new EffectId(baseFileName);
                }
                catch (FormatException)
                {
                    BHLogger.LogWarning($"Skipping non-guid effect library file: {file.Name}", null, nameof(EffectLibraryService));
                    continue;
                }
                // A duplicate id under two extensions (e.g. manually placed by the player) is only
                // ever loaded once per Fetch - SaveEffect itself never lets that happen.
                if (_byId.ContainsKey(effectId)) continue;

                // A NEWER FILE IS LEFT OUT, not listed and not degraded: older and current ones are shown,
                // and one this build cannot read is the player's to update for, not a modal per file.
                EffectData effect;
                try
                {
                    (effect, _) = await _fileLoader.LoadEnvelope<EffectData>(directory, baseFileName, token);
                }
                catch (NewerGenerationException e)
                {
                    BHLogger.LogWarning($"Skipping {file.Name}: {e.Message}", null, nameof(EffectLibraryService));
                    continue;
                }
                if (effect == null) continue;

                _byId[effectId] = effect;
                _list.Add(effect);
                _entriesUpdated.OnNext(Unit.Default);
            }
        }

        /// <summary> Writes an effect to the device library. Throws if a file for this EffectId already exists - no silent overwrite. </summary>
        public async UniTask SaveEffect(EffectData effect, SerializationType format, CancellationToken token = default)
        {
            var directory = PathUtils.GetEffectsDirectoryInfo();
            if (!directory.Exists) directory.Create();

            if (PathUtils.FindDataFile(directory, effect.EffectId.value.ToString()) != null)
                throw new InvalidOperationException($"An effect library file for {effect.EffectId} already exists.");

            await _fileLoader.SaveEnvelope(directory, effect.EffectId.value.ToString(), effect, format, token);

            _byId[effect.EffectId] = effect;
            _list.Add(effect);
            _entriesUpdated.OnNext(Unit.Default);
        }

        /// <summary> Deletes an effect's file from the device library, if present. No-op if it's already gone. </summary>
        public void DeleteEffect(EffectId effectId)
        {
            var directory = PathUtils.GetEffectsDirectoryInfo();
            var resolved = PathUtils.FindDataFile(directory, effectId.value.ToString());
            resolved?.File.Delete();

            if (_byId.Remove(effectId, out var effect))
                _list.Remove(effect);
            _entriesUpdated.OnNext(Unit.Default);
        }
    }
}
