using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Resources;
using BH.GameEditor.Services;
using BH.SDK.Models.Collections;
using BH.SDK.Models.Resources;
using BH.SDK.Rules;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Services.Collections;
using BH.SDK.Services.Content;
using BH.SDK.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services
{
    /// <summary> Asks the author how to settle the conflicts of one import. </summary>
    public interface IResourceConflictResolver
    {
        /// <summary> One answer per conflicting entry, or null when the author cancelled the import. </summary>
        UniTask<Dictionary<ResourceRef, ConflictAnswer>> AskAsync(IReadOnlyList<ImportEntry> conflicts,
            LevelResources incoming, CancellationToken token);
    }

    // EVERY WAY A RESOURCE ENTERS THE OPEN LEVEL FROM OUTSIDE IT goes through here: a collection's
    // checklist, a row of a library browser, a Library pick in a search picker. Each is the SDK's
    // CollectionImportPlanner (closure, identity, fresh ids, free file names) followed by the same four
    // steps - ask about conflicts, copy media into the level folder, load the file resources, and stage
    // every add plus the credits as ONE undo step, since the author made one decision.
    //
    // THE PERSONAL LIBRARY IS A COLLECTION WITH NO MANIFEST: an entry there is wrapped as a one-resource
    // collection (`FromLibrary`) and planned exactly the same way, which is what replaced the two answers
    // the old paths gave an id the level already had - the browser threw and the picker silently kept
    // the level's copy. Both now ask.
    //
    // LOADING HAPPENS BEFORE STAGING, as LevelResourcesService.AddTexture does it: a texture, font or
    // clip is registered with RegistryManager asynchronously, and an operation must stay synchronous.
    // A load that fails aborts the whole import before anything is staged.

    /// <summary> Imports resources from a collection or the personal library into the open level. </summary>
    public sealed class CollectionImportService
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly RegistryManager _registryManager;
        private readonly IResourceConflictResolver _conflicts;
        private readonly UserLogger _logger;

        public CollectionImportService(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            RegistryManager registryManager, IResourceConflictResolver conflicts, UserLogger logger)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _registryManager = registryManager;
            _conflicts = conflicts;
            _logger = logger;
        }

        /// <summary> A personal-library model as a one-resource collection with no store. </summary>
        public static CollectionContent FromLibrary<TModel>(TModel model) where TModel : class
        {
            var resources = new LevelResources();
            switch (model)
            {
                case SDK.Models.Objects.Prefab prefab: resources.Prefabs.Add(prefab.PrefabId, prefab); break;
                case SDK.Models.Data.ThemeData theme: resources.Themes.Add(theme.ThemeId, theme); break;
                case SDK.Models.Data.CompositeShape shape: resources.CompositeShapes.Add(shape.ShapeId, shape); break;
                case SDK.Models.Data.EffectData effect: resources.Effects.Add(effect.EffectId, effect); break;
            }

            return new CollectionContent(new ResourceCollection(), resources, SerializationType.Json, null);
        }

        /// <summary> Imports the selection and everything it needs as one undo step. False when there was
        /// no level, the author cancelled, or a file could not be brought in (already reported). </summary>
        public async UniTask<bool> ImportAsync(CollectionContent source, IEnumerable<ResourceRef> selection,
            CancellationToken token = default)
        {
            using var builder = _levelEditor.BeginGroup(_operationPool, _gameData, "op_group_import-resources");
            var staged = await StageAsync(source, selection, builder, token);
            if (staged == null) return false;
            if (builder.Count == 0)
            {
                _logger.InfoKey("editor_collections_import-nothing");
                return true;
            }

            builder.Commit();
            _logger.InfoKey("editor_collections_imported", staged.Count);
            return true;
        }

        /// <summary> Plans, asks, copies, loads and stages the import into a group the caller commits -
        /// how a picker imports and assigns in one step. What was staged (its Remap says where each id
        /// landed), or null when the import cannot go ahead - already reported. </summary>
        public async UniTask<CollectionImportResult> StageAsync(CollectionContent source,
            IEnumerable<ResourceRef> selection, GroupBuilder builder, CancellationToken token = default)
        {
            if (!_gameData.ValidLevel || source == null) return null;

            var levelFolder = _gameData.ResourceContext.LevelBase;

            // Both sides' file digests, so a texture or a track the level already holds is pointed at
            // instead of copied in again under a "_1" name. The personal library has no store and no
            // files; a level with no folder yet has nothing to match.
            var sourceFingerprints = await MediaFingerprints.ComputeAsync(source.Resources, source.Store, token);
            var targetFingerprints = string.IsNullOrEmpty(levelFolder) || !Directory.Exists(levelFolder)
                ? null
                : await MediaFingerprints.ComputeAsync(_gameData.Level.Resources,
                    new DirectoryContentStore(new DirectoryInfo(levelFolder), "level"), token);

            var plan = CollectionImportPlanner.Plan(_gameData.Level.Resources, _gameData.MetaInfo.Meta, source, selection,
                ExistingFileNames(levelFolder), sourceFingerprints, targetFingerprints);

            Dictionary<ResourceRef, ConflictAnswer> answers = null;
            if (plan.HasConflicts)
            {
                var conflicts = new List<ImportEntry>();
                foreach (var entry in plan.Entries)
                    if (entry.State == ImportEntryState.Conflict)
                        conflicts.Add(entry);
                answers = await _conflicts.AskAsync(conflicts, source.Resources, token);
                if (answers == null) return null;
            }

            var result = plan.Resolve(answers);

            // The one cap nothing else checks in front of the gesture: LevelRules.MaxPrefabs is only a
            // rule attribute, so it would surface in the Rules tab after the level is already over it.
            if (_gameData.Level.Resources.Prefabs.Count + result.Added.Prefabs.Count > LevelRules.MaxPrefabs)
            {
                _logger.ErrorKey("editor_prefabs_limit-reached", LevelRules.MaxPrefabs);
                return null;
            }

            if (!await CopyFilesAsync(source, result, levelFolder, token)) return null;
            if (!await LoadAsync(result, token)) return null;

            // Files first, then the shapes the prefabs draw, then everything that may point at them -
            // the order the ops' own Redo expects of what already exists.
            foreach (var texture in result.Added.Textures.Values)
                builder.Add<OpLevelAddTextureResource>().Init(texture, _registryManager);
            foreach (var font in result.Added.Fonts.Values)
                builder.Add<OpLevelAddFontResource>().Init(font, _registryManager);
            foreach (var audio in result.Added.Audios.Values)
                builder.Add<OpLevelAddAudioResource>().Init(audio, _registryManager);
            foreach (var shape in result.Added.CompositeShapes.Values)
                builder.Add<OpLevelAddShapeResource>().Init(shape, _registryManager);
            foreach (var theme in result.Added.Themes.Values)
                builder.Add<OpLevelAddThemeResource>().Init(theme);
            foreach (var effect in result.Added.Effects.Values)
                builder.Add<OpLevelAddEffectResource>().Init(effect);
            foreach (var prefab in result.Added.Prefabs.Values)
                builder.Add<OpLevelAddPrefabResource>().Init(prefab);

            if (result.Meta.Count > 0)
                builder.Add<OpMetaMergeResourceRecords>().Init(result.Meta);

            return result;
        }

        // Straight into the level folder under the free names the plan chose. A collection read from a
        // folder on disk has a DirectoryContentStore; the personal library has no files at all.
        private async UniTask<bool> CopyFilesAsync(CollectionContent source, CollectionImportResult result,
            string levelFolder, CancellationToken token)
        {
            if (result.Files.Count == 0) return true;
            if (source.Store == null || string.IsNullOrEmpty(levelFolder))
            {
                _logger.ErrorKey("editor_collections_import-no-files");
                return false;
            }

            try
            {
                Directory.CreateDirectory(levelFolder);
                foreach (var file in result.Files)
                {
                    using var input = await source.Store.OpenReadAsync(file.SourcePath, token);
                    using var output = File.Create(Path.Combine(levelFolder, file.DestinationFileName));
                    await input.CopyToAsync(output, 81920, token);
                }

                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                _logger.ErrorKey("editor_collections_import-copy-failed", exception.Message);
                return false;
            }
        }

        private async UniTask<bool> LoadAsync(CollectionImportResult result, CancellationToken token)
        {
            var context = _gameData.ResourceContext;
            foreach (var texture in result.Added.Textures.Values)
                if (!await _registryManager.AddUserTexture(texture, context, token)) return Failed(texture);
            foreach (var font in result.Added.Fonts.Values)
                if (!await _registryManager.AddUserFont(font, context, token)) return Failed(font);
            foreach (var audio in result.Added.Audios.Values)
                if (!await _registryManager.AddUserAudio(audio, context, token)) return Failed(audio);
            return true;
        }

        private bool Failed(Resource resource)
        {
            var name = resource.Sources.Count > 0 ? resource.Sources[0].Uri : string.Empty;
            _logger.ErrorKey("editor_collections_import-load-failed", name);
            return false;
        }

        private static List<string> ExistingFileNames(string folder)
        {
            var names = new List<string>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return names;

            foreach (var file in Directory.EnumerateFiles(folder))
                names.Add(Path.GetFileName(file));
            return names;
        }
    }
}
