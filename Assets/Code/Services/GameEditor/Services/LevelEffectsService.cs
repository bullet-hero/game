using BH.GameEditor;
using BH.GameEditor.Operations.Resources;
using BH.GameEditor.Services;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Add/remove an Effect resource on the currently open level. Same shape as LevelThemesService
    /// - effects are pure in-editor-authored data, no file/URI/async load step, just operation
    /// dispatch + id allocation. Unlike LevelThemesService there is no UpdateEffect: per-field
    /// edits already go through the OpLevelObjectEffectXxx operations (EffectId-keyed, reused by
    /// both InspectorEffect and EffectEditorView), each with its own undo step, so there's nothing
    /// left to atomically replace here.
    /// </summary>
    public class LevelEffectsService
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;

        public LevelEffectsService(GameData gameData, LevelEditor levelEditor, OperationPool operationPool)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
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
    }
}
