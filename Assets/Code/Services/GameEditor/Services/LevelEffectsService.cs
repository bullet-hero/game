using System;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations.Resources;
using BH.GameEditor.Services;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization.Serializers;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Add/remove/update an Effect resource on the currently open level. Same shape as
    /// LevelThemesService - effects are pure in-editor-authored data, no file/URI/async load step,
    /// just operation dispatch + id allocation. UpdateEffect is EffectEditorView's atomic Save
    /// (a locally-edited draft EffectData replacing the real one in one undo step) - the docked
    /// Inspector's "Effect" tab (InspectorEffectView) still edits live, field-by-field, through the
    /// OpLevelObjectEffectXxx operations (EffectId-keyed, reused by both InspectorEffect and
    /// EffectEditorView's InspectorEffect/Groups/* views via their deferred mode). AddFromLibrary/
    /// ExportToLibrary bridge to EffectLibraryService's device-wide file library (see that class).
    /// </summary>
    public class LevelEffectsService
    {
        // What a freshly minted effect is called, shared by the resource tab's Add button and by the
        // picker's own Create - two call sites that must not name the same thing differently.
        public const string DefaultName = "New Effect";

        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly EffectLibraryService _effectLibrary;

        public LevelEffectsService(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            EffectLibraryService effectLibrary)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _effectLibrary = effectLibrary;
        }

        /// <summary> Creates a brand new effect resource with default values, returning its freshly allocated id. </summary>
        public EffectId AddEffect(string name)
        {
            var effectId = EffectId.NewGuid();
            var effectData = new EffectData { EffectId = effectId, Name = name };

            var operation = _operationPool.Get<OpLevelAddEffectResource>();
            operation.Init(effectData);
            _levelEditor.Execute(operation, _gameData);
            return effectId;
        }
        public void RemoveEffect(EffectId effectId)
        {
            var operation = _operationPool.Get<OpLevelRemoveEffectResource>();
            operation.Init(effectId);
            _levelEditor.Execute(operation, _gameData);
        }
        /// <summary> Replaces an existing effect's whole data (name + every field group) in one atomic undo step. </summary>
        public void UpdateEffect(EffectId effectId, EffectData newData)
        {
            var operation = _operationPool.Get<OpLevelUpdateEffectResource>();
            operation.Init(effectId, newData);
            _levelEditor.Execute(operation, _gameData);
        }
        /// <summary>
        /// Replaces an existing effect's id (remove the old entry, add newData - which already
        /// carries the new EffectId - as a new one) - two undo steps, not one atomic op, same
        /// trade-off as LevelThemesService.ReplaceThemeId. Any EffectObject still referencing
        /// oldEffectId is left as-is and falls back to EffectState.Default at render time (see
        /// BuildInstancesJob), same as EffectId.Null.
        /// </summary>
        public void ReplaceEffectId(EffectId oldEffectId, EffectData newData)
        {
            var removeOperation = _operationPool.Get<OpLevelRemoveEffectResource>();
            removeOperation.Init(oldEffectId);
            _levelEditor.Execute(removeOperation, _gameData);

            var addOperation = _operationPool.Get<OpLevelAddEffectResource>();
            addOperation.Init(newData);
            _levelEditor.Execute(addOperation, _gameData);
        }

        /// <summary> Imports an effect from the device library into the current level, keeping its original EffectId. Throws if that id is already present in this level's Resources. </summary>
        public void AddFromLibrary(EffectId effectId)
        {
            if (!_effectLibrary.Effects.TryGetValue(effectId, out var effect))
                throw new InvalidOperationException($"No effect library file found for {effectId}.");
            if (_gameData.Level.Resources.Effects.ContainsKey(effectId))
                throw new InvalidOperationException($"Effect {effectId} already exists in this level's resources.");

            var operation = _operationPool.Get<OpLevelAddEffectResource>();
            operation.Init(effect.Copy());
            _levelEditor.Execute(operation, _gameData);
        }
        /// <summary> Exports an effect from the current level into the device library. Throws if a library file for its EffectId already exists. </summary>
        public UniTask ExportToLibrary(EffectId effectId, CancellationToken token = default)
        {
            var effect = _gameData.Level.Resources.Effects[effectId];
            var format = _gameData.Settings.GameEditor.Serialization.ResourcesMode;
            return _effectLibrary.SaveEffect(effect.Copy(), format, token);
        }
    }
}
