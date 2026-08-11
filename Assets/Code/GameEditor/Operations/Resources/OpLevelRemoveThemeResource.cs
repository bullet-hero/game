using BH.Core;
using BH.Core.Models;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelRemoveThemeResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_remove_theme_resource";

        private ThemeId _themeId;
        private ThemeData _cachedTheme;

        public void Init(ThemeId themeId) => _themeId = themeId;
        public override void Reset()
        {
            _themeId = ThemeId.Null;
            _cachedTheme = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Themes.TryGetValue(_themeId, out var theme)) return;

            _cachedTheme = theme;
            level.Resources.Themes.Remove(_themeId);
            levelState.Themes.Matrices.Remove(_themeId);
            // Dropping the one translucent theme can turn ThemeRef objects opaque - see
            // OpLevelAddThemeResource for why the whole scope is walked.
            ShapeVerdictResync.ResyncAll(level.Game, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedTheme == null) return;

            level.Resources.Themes.Add(_themeId, _cachedTheme);
            levelState.Themes.Matrices.Add(_themeId, new ThemeMatrix(_cachedTheme));
            ShapeVerdictResync.ResyncAll(level.Game, ref levelState);
        }
    }
}
