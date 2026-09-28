using BH.Core;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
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
    /// best-effort lookup into GameResources.ThemeMatrixPresets (game-defined, name = the
    /// ScriptableObject's own asset name since presets carry no separate Name field) or
    /// Level.Resources.Themes (user-defined, name = Theme.Name). A ThemeId is a guid, so which tier
    /// an id belongs to is decided by which collection holds it, never by its value. A theme can Exist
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

        // A SLOT name answers only from the level's own themes, and that is not the gap it looks
        // like: a game-defined preset is a SerializableGuid and a float4[], with no ThemeData
        // anywhere, so there is nowhere for a slot name to live on one. Callers show nothing rather
        // than a placeholder - "(unnamed)" in a label beside a swatch reads as data.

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
