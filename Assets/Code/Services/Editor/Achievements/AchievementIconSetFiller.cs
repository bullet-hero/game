using System.Collections.Generic;
using System.IO;
using System.Text;
using BH.Services.Shared.Achievements;
using BH.Shared.Logging;
using UnityEditor;
using UnityEngine;

namespace BH.Services.Editor.Achievements
{
    // Rebuilds the icon set from the folder: one sprite named after each catalog id, plus `hidden`. An entry
    // whose id left the catalog goes; an id with no sprite is reported, never invented.

    /// <summary> Fills <see cref="AchievementIconSet"/> from the achievement sprites. </summary>
    public static class AchievementIconSetFiller
    {
        public const string SpritesFolder = "Assets/Art/Sprites/Achievements";
        public const string AssetPath = "Assets/Settings/Achievements/AchievementIcons.asset";
        public const string HiddenSpriteName = "hidden";

        [MenuItem("Tools/Achievements/Fill Icon Set")]
        public static void Fill()
        {
            var set = AssetDatabase.LoadAssetAtPath<AchievementIconSet>(AssetPath);
            if (set == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath)!);
                set = ScriptableObject.CreateInstance<AchievementIconSet>();
                AssetDatabase.CreateAsset(set, AssetPath);
            }

            var sprites = FindSprites();
            var entries = new List<AchievementIconSet.Entry>();
            var missing = new List<string>();

            foreach (var definition in AchievementCatalog.All)
            {
                if (sprites.TryGetValue(definition.Id, out var sprite))
                    entries.Add(new AchievementIconSet.Entry { Id = definition.Id, Icon = sprite });
                else missing.Add(definition.Id);
            }

            sprites.TryGetValue(HiddenSpriteName, out var hidden);
            if (hidden == null) missing.Add(HiddenSpriteName);

            set.EditorAssign(entries, hidden);
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();

            var report = new StringBuilder($"Achievement icons: {entries.Count} of {AchievementCatalog.All.Count} filled");
            if (missing.Count > 0) report.Append($"; no sprite for: {string.Join(", ", missing)}");

            if (missing.Count > 0) BHLogger.LogWarning(report.ToString(), null, nameof(AchievementIconSetFiller));
            else BHLogger.Log(report.ToString(), null, nameof(AchievementIconSetFiller));
        }

        /// <summary> Every sprite under <see cref="SpritesFolder"/>, by its name. </summary>
        public static Dictionary<string, Sprite> FindSprites()
        {
            var result = new Dictionary<string, Sprite>();
            if (!AssetDatabase.IsValidFolder(SpritesFolder)) return result;

            foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { SpritesFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null) result[Path.GetFileNameWithoutExtension(path)] = sprite;
            }

            return result;
        }
    }
}
