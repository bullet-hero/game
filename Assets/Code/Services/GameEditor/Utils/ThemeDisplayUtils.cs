using BH.Core;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Utils
{
    /// <summary> "Does this ThemeId exist / what is it called" for anything displaying a theme reference.
    /// Exists comes from GameData.LevelState.Themes.Matrices (what rendering reads); TryGetName is best-
    /// effort into the game presets or Level.Resources.Themes. A theme can Exist without a name, never the
    /// reverse. </summary>
    public static class ThemeDisplayUtils
    {
        public static bool Exists(GameData gameData, ThemeId themeId) =>
            themeId.IsEnabled() && gameData.LevelState.Themes.Matrices.ContainsKey(themeId);

        public static bool TryGetName(GameData gameData, GameResources gameResources, ThemeId themeId, out string name)
        {
            name = null;
            if (!themeId.IsEnabled()) return false;

            foreach (var preset in gameResources.ThemeMatrixPresets)
            {
                if (preset.ThemeId != themeId) continue;
                name = preset.name;
                return true;
            }

            if (gameData.ValidLevel && gameData.Level.Resources.Themes.TryGetValue(themeId, out var theme))
            {
                name = theme.Name;
                return true;
            }
            return false;
        }

        // A slot name answers only from the level's own themes: a game-defined preset has no ThemeData to
        // hold one. Callers show nothing rather than "(unnamed)", which beside a swatch reads as data.

        /// <summary> The author's label for one slot of a level theme, if there is one. </summary>
        public static bool TryGetSlotName(GameData gameData, ThemeId themeId, int index, out string name)
        {
            name = null;
            if (!themeId.IsEnabled()) return false;
            if (index < ValueRules.MinThemeIndex || index > ValueRules.MaxThemeIndex) return false;
            if (!gameData.ValidLevel) return false;
            if (!gameData.Level.Resources.Themes.TryGetValue(themeId, out var theme)) return false;
            if (theme.ColorNames == null || index >= theme.ColorNames.Count) return false;

            name = theme.ColorNames[index];

            // Whitespace is not a name. The editor already trims what it writes, but a file can be
            // hand-edited and the caller's fallback has to win over a label made of three spaces.
            return !string.IsNullOrWhiteSpace(name);
        }
    }
}
