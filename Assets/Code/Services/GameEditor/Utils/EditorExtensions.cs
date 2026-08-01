using BH.GameEditor;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Utils
{
    public static class EditorExtensions
    {
        // Pins TargetScope/TargetCounter to whichever scope is currently active (level.Game by
        // default, or a Prefab's own template while Prefab Mode is open - see GameData.
        // ActiveObjectScope/PrefabModeService) for the WHOLE lifetime of this operation, including
        // every later Undo/Redo replay from the undo stack - see LevelEditorOperation.TargetScope's
        // own doc comment for why this must only ever happen here, on the FIRST Execute, not on
        // every Redo/Undo. PrefabResyncService reacts to the resulting LevelEditor.AnyApplied signal
        // to fan the edit out to every other placement of the same prefab, if any.
        public static void Execute(this LevelEditor editor, LevelEditorOperation operation, GameData gameData)
        {
            operation.TargetScope = gameData.ActiveObjectScope;
            operation.TargetCounter = gameData.ActivePrefabId == null
                ? gameData.Level.Settings
                : (IObjectIdCounter)gameData.ActiveObjectScope;

            editor.Execute(operation, gameData.Level, gameData.MetaInfo.Meta, ref gameData.LevelState);
        }
        public static LevelEditorOperation Redo(this LevelEditor editor, GameData gameData)
        {
            return editor.Redo(gameData.Level, gameData.MetaInfo.Meta, ref gameData.LevelState);
        }
        public static LevelEditorOperation Undo(this LevelEditor editor, GameData gameData)
        {
            return editor.Undo(gameData.Level, gameData.MetaInfo.Meta, ref gameData.LevelState);
        }
    }
}
