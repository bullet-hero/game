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
    /// Device-wide (not per-level) shared library of reusable Themes, backed by
    /// PersistentData/resources/themes/&lt;ThemeId&gt;.json|bson - lets the in-game level editor
    /// import a theme into any level and export a level's theme back out for reuse/sharing. Same
    /// shape as LevelsExplorer/LevelsCache (scan a folder, cache by id, Subject for UI rebuild), but
    /// collapsed into one service since there's no "currently active" special case to track here.
    /// List is appended to (and EntriesUpdated fired) one entry at a time during Fetch, same as
    /// LevelsCache.RegisterLoad - so a ListView bound directly to List can grow incrementally via
    /// RefreshItems() without ever rebuilding the whole thing, and a folder with many files doesn't
    /// block a single frame (each file read is its own awaited step, spread across frames).
    /// </summary>
    public class ThemeLibraryService
    {
        private readonly FileLoaderService _fileLoader;

        private readonly Dictionary<ThemeId, ThemeData> _byId = new();
        public IReadOnlyDictionary<ThemeId, ThemeData> Themes => _byId;

        // Exposed as the concrete mutable List (same as LevelsCache.List) so a ListView can bind
        // itemsSource directly to it - UI Toolkit's ListView requires a non-generic IList, which
        // List<T> already implements.
        private readonly List<ThemeData> _list = new();
        public List<ThemeData> List => _list;

        private readonly Subject<Unit> _entriesUpdated = new();
        public IObservable<Unit> EntriesUpdated => _entriesUpdated;

        public ThemeLibraryService(FileLoaderService fileLoader)
        {
            _fileLoader = fileLoader;
        }

        public async UniTask Fetch(CancellationToken token = default)
        {
            _byId.Clear();
            _list.Clear();
            _entriesUpdated.OnNext(Unit.Default);

            var directory = PathUtils.GetThemesDirectoryInfo();
            if (!directory.Exists)
            {
                directory.Create();
                return;
            }

            foreach (var file in directory.EnumerateFiles())
            {
                if (!SerializationTypeExtensions.TryFromFileExtension(file.Extension, out _)) continue;

                var baseFileName = Path.GetFileNameWithoutExtension(file.Name);

                ThemeId themeId;
                try
                {
                    themeId = new ThemeId(baseFileName);
                }
                catch (FormatException)
                {
                    BHLogger.LogWarning($"Skipping non-guid theme library file: {file.Name}", null, nameof(ThemeLibraryService));
                    continue;
                }
                // A duplicate id under two extensions (e.g. manually placed by the player) is only
                // ever loaded once per Fetch - SaveTheme itself never lets that happen.
                if (_byId.ContainsKey(themeId)) continue;

                // A NEWER FILE IS LEFT OUT, not listed and not degraded: older and current ones are shown,
                // and one this build cannot read is the player's to update for, not a modal per file.
                ThemeData theme;
                try
                {
                    (theme, _) = await _fileLoader.LoadEnvelope<ThemeData>(directory, baseFileName, token);
                }
                catch (NewerGenerationException e)
                {
                    BHLogger.LogWarning($"Skipping {file.Name}: {e.Message}", null, nameof(ThemeLibraryService));
                    continue;
                }
                if (theme == null) continue;

                _byId[themeId] = theme;
                _list.Add(theme);
                _entriesUpdated.OnNext(Unit.Default);
            }
        }

        /// <summary> Writes a theme to the device library. Throws if a file for this ThemeId already exists - no silent overwrite. </summary>
        public async UniTask SaveTheme(ThemeData theme, SerializationType format, CancellationToken token = default)
        {
            var directory = PathUtils.GetThemesDirectoryInfo();
            if (!directory.Exists) directory.Create();

            if (PathUtils.FindDataFile(directory, theme.ThemeId.value.ToString()) != null)
                throw new InvalidOperationException($"A theme library file for {theme.ThemeId} already exists.");

            await _fileLoader.SaveEnvelope(directory, theme.ThemeId.value.ToString(), theme, format, token);

            _byId[theme.ThemeId] = theme;
            _list.Add(theme);
            _entriesUpdated.OnNext(Unit.Default);
        }

        /// <summary> Deletes a theme's file from the device library, if present. No-op if it's already gone. </summary>
        public void DeleteTheme(ThemeId themeId)
        {
            var directory = PathUtils.GetThemesDirectoryInfo();
            var resolved = PathUtils.FindDataFile(directory, themeId.value.ToString());
            resolved?.File.Delete();

            if (_byId.Remove(themeId, out var theme))
                _list.Remove(theme);
            _entriesUpdated.OnNext(Unit.Default);
        }
    }
}
