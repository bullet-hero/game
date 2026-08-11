using BH.Core;
using BH.Core.Models;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Values;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelAddThemeResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_add_theme_resource";

        private ThemeData _theme;

        public void Init(ThemeData theme) => _theme = theme;
        public override void Reset() => _theme = null;

        // A ThemeRef colour is opaque only if it is opaque in EVERY reachable theme, so adding one
        // more theme can turn objects the author never selected transparent. Only level.Game is
        // walked: a Prefab template's own objects have no LevelState entry, their materialized
        // copies live here (see ShapeVerdictResync).
        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.Themes.Add(_theme.ThemeId, _theme);
            levelState.Themes.Matrices.Add(_theme.ThemeId, new ThemeMatrix(_theme));
            ShapeVerdictResync.ResyncAll(level.Game, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.Themes.Remove(_theme.ThemeId);
            levelState.Themes.Matrices.Remove(_theme.ThemeId);
            ShapeVerdictResync.ResyncAll(level.Game, ref levelState);
        }
    }
}
