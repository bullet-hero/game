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
    /// Add/remove/update an Effect resource on the currently open level. Same shape as
    /// LevelThemesService - effects are pure in-editor-authored data, no file/URI/async load step,
    /// just operation dispatch + id allocation. UpdateEffect is EffectEditorView's atomic Save
    /// (a locally-edited draft EffectData replacing the real one in one undo step) - the docked
    /// Inspector's "Effect" tab (InspectorEffectView) still edits live, field-by-field, through the
    /// OpLevelObjectEffectXxx operations (EffectId-keyed, reused by both InspectorEffect and
    /// EffectEditorView's InspectorEffect/Groups/* views via their deferred mode).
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
        /// <summary> Replaces an existing effect's whole data (name + every field group) in one atomic undo step. </summary>
        public void UpdateEffect(EffectId effectId, EffectData newData)
        {
            var operation = _operationPool.Get<OpLevelUpdateEffectResource>();
            operation.Init(effectId, newData);
            _levelEditor.Execute(operation, _gameData);
        }
    }
}
