using System.Collections.Generic;
using BH.Core;
using BH.Core.Models;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelUpdateThemeResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_update_theme_resource";

        private ThemeId _themeId;
        private string _newName;
        private Color4Value[] _newMatrix;
        private List<string> _newColorNames;
        private string _cachedOldName;
        private Color4Value[] _cachedOldMatrix;
        private List<string> _cachedOldColorNames;

        // Slot names arrive in the SAME operation as the colours, deliberately: naming a slot is
        // part of editing the palette, and splitting it would put two entries in the history for
        // one save of one modal. null means this palette has no names at all.
        public void Init(ThemeId themeId, string newName, Color4Value[] newMatrix, List<string> newColorNames)
        {
            _themeId = themeId;
            _newName = newName;
            _newMatrix = newMatrix;
            _newColorNames = newColorNames;
        }
        public override void Reset()
        {
            _themeId = ThemeId.Null;
            _newName = null;
            _newMatrix = null;
            _newColorNames = null;
            _cachedOldName = null;
            _cachedOldMatrix = null;
            _cachedOldColorNames = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Themes.TryGetValue(_themeId, out var theme)) return;

            _cachedOldName = theme.Name;
            _cachedOldMatrix = theme.Matrix;
            _cachedOldColorNames = theme.ColorNames;
            theme.Name = _newName;
            theme.Matrix = _newMatrix;
            theme.ColorNames = _newColorNames;
            levelState.Themes.Matrices[_themeId] = new ThemeMatrix(theme);
            // An alpha typed into one theme slot decides the Auto verdict of every ThemeRef object
            // pointing at it - see OpLevelAddThemeResource for why the whole scope is walked.
            ShapeVerdictResync.ResyncAll(level.Game, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedOldMatrix == null) return;
            if (!level.Resources.Themes.TryGetValue(_themeId, out var theme)) return;

            theme.Name = _cachedOldName;
            theme.Matrix = _cachedOldMatrix;
            theme.ColorNames = _cachedOldColorNames;
            levelState.Themes.Matrices[_themeId] = new ThemeMatrix(theme);
            ShapeVerdictResync.ResyncAll(level.Game, ref levelState);
        }
    }
}
