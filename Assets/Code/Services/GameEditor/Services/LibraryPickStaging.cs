using System;
using System.Threading;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services
{
    // WHAT A SEARCH PICKER'S LIBRARY TIER COSTS ITS CALLER. An entry in that tier is a theme, shape or
    // effect this level does not hold yet, so writing its id straight into a field would leave a
    // reference resolving to nothing. The caller asks NeedsImport first; when the answer is yes it
    // opens a group, stages the import here (with everything the resource needs, and the author asked
    // about a conflicting id), and assigns the id this returns - which is not always the id picked, since
    // "import as a copy" mints a new one.
    //
    // PREFABS HAVE THEIR OWN DOOR, LevelPrefabsService.StageFromLibraryAsync, which predates this and
    // routes through the same importer.

    /// <summary> Imports a picked library theme, shape or effect in the caller's own undo step. </summary>
    public sealed class LibraryPickStaging
    {
        private readonly GameData _gameData;
        private readonly ThemeLibraryService _themes;
        private readonly ShapeLibraryService _shapes;
        private readonly EffectLibraryService _effects;
        private readonly CollectionImportService _importer;

        public LibraryPickStaging(GameData gameData, ThemeLibraryService themes, ShapeLibraryService shapes,
            EffectLibraryService effects, CollectionImportService importer)
        {
            _gameData = gameData;
            _themes = themes;
            _shapes = shapes;
            _effects = effects;
            _importer = importer;
        }

        /// <summary> Whether assigning this id needs an import first: the level lacks it and a library offers it. </summary>
        public bool NeedsImport(ThemeId id)
            => _gameData.ValidLevel && id.IsEnabled() && !_gameData.Level.Resources.Themes.ContainsKey(id)
               && _themes.ById.ContainsKey(id);

        /// <inheritdoc cref="NeedsImport(ThemeId)"/>
        public bool NeedsImport(ShapeId id)
            => _gameData.ValidLevel && id.IsEnabled() && !_gameData.Level.Resources.CompositeShapes.ContainsKey(id)
               && _shapes.ById.ContainsKey(id);

        /// <inheritdoc cref="NeedsImport(ThemeId)"/>
        public bool NeedsImport(EffectId id)
            => _gameData.ValidLevel && id.IsEnabled() && !_gameData.Level.Resources.Effects.ContainsKey(id)
               && _effects.ById.ContainsKey(id);

        /// <summary> Stages the import of a library theme; the id to assign, or null. </summary>
        public async UniTask<ThemeId?> Stage(ThemeId id, GroupBuilder builder, CancellationToken token = default)
        {
            var entry = _themes.Find(id);
            var result = await StageEntry(entry?.Collection?.Content, entry?.Model, ResourceRef.Of(id), builder, token);
            return result?.AsTheme;
        }

        /// <summary> Stages the import of a library shape; the id to assign, or null. </summary>
        public async UniTask<ShapeId?> Stage(ShapeId id, GroupBuilder builder, CancellationToken token = default)
        {
            var entry = _shapes.Find(id);
            var result = await StageEntry(entry?.Collection?.Content, entry?.Model, ResourceRef.Of(id), builder, token);
            return result?.AsShape;
        }

        /// <summary> Stages the import of a library effect; the id to assign, or null. </summary>
        public async UniTask<EffectId?> Stage(EffectId id, GroupBuilder builder, CancellationToken token = default)
        {
            var entry = _effects.Find(id);
            var result = await StageEntry(entry?.Collection?.Content, entry?.Model, ResourceRef.Of(id), builder, token);
            return result?.AsEffect;
        }

        private async UniTask<ResourceRef?> StageEntry<TModel>(SDK.Services.Collections.CollectionContent collection,
            TModel model, ResourceRef reference, GroupBuilder builder, CancellationToken token) where TModel : class
        {
            if (model == null) return null;

            var source = collection ?? CollectionImportService.FromLibrary(model);
            var staged = await _importer.StageAsync(source, new[] { reference }, builder, token);
            if (staged == null) return null;

            return staged.Remap.Map(reference);
        }
    }
}
