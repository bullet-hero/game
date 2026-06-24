using BH.GameEditor;
using BH.GameEditor.Base;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Utils
{
    public static class EditorExtensions
    {
        public static void Execute(this LevelEditor editor, LevelEditorOperation operation, GameData gameData)
        {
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