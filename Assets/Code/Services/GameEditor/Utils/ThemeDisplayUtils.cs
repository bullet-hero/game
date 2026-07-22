using BH.Core;
using BH.SDK.Models.Primitives;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Shared "does this ThemeId exist / what's it called" lookups for anything displaying a theme
    /// reference (InspectorEventKeyThemeView's button, ThemeRefSelectorView's Prev/Next panels).
    /// Existence and name are deliberately separate concerns resolved from different sources:
    /// Exists is decided purely by GameData.LevelState.Themes.Matrices (the same runtime
    /// NativeHashMap&lt;ThemeId, ThemeMatrix&gt; ResolveColor/FrameMath.GetTheme reads - the single
    /// source of truth for "does this id actually render to something"), while TryGetName is a
    /// best-effort lookup into GameResources.ThemeMatrixPresets (game-defined, id &gt;= 1, name = the
    /// ScriptableObject's own asset name since presets carry no separate Name field) or
    /// Level.Resources.Themes (user-defined, id &lt;= -1, name = Theme.Name). A theme can Exist
    /// without a name resolving (treat as "(unnamed)"), but never the other way - gating existence
    /// on the name lookup instead (the original, wrong approach) made every game-defined theme read
    /// as "not found" the moment Level.Resources.Themes - which never contains game-defined entries
    /// at all - was checked alone.
    /// </summary>
    public static class ThemeDisplayUtils
    {
        public static bool Exists(GameData gameData, ThemeId themeId) =>
            themeId.IsEnabled() && gameData.LevelState.Themes.Matrices.ContainsKey(themeId);

        public static bool TryGetName(GameData gameData, GameResources gameResources, ThemeId themeId, out string name)
        {
            name = null;
            if (!themeId.IsEnabled()) return false;

            if (themeId.IsGameDefined())
            {
                foreach (var preset in gameResources.ThemeMatrixPresets)
                {
                    if (preset.ThemeId != themeId) continue;
                    name = preset.name;
                    return true;
                }
                return false;
            }

            if (gameData.ValidLevel && gameData.Level.Resources.Themes.TryGetValue(themeId, out var theme))
            {
                name = theme.Name;
                return true;
            }
            return false;
        }
    }
}
