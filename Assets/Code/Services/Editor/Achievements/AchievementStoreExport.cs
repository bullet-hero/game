using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BH.Services.Editor.Localization;
using BH.Services.Shared.Achievements;
using BH.Shared.Logging;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;

namespace BH.Services.Editor.Achievements
{
    // Everything a store console needs, written OUTSIDE Assets/. Icons come from each sprite's SOURCE png,
    // never the atlas, and no import setting is touched. Formats and their assumptions:
    // Docs/Architecture/ACHIEVEMENTS.md, "The store kit"

    /// <summary> Writes the store kit: Steam icons and localization, the Play Console import files and the
    /// catalog as JSON. </summary>
    public static class AchievementStoreExport
    {
        public const int SteamIconSize = 256;
        public const int PlayIconSize = 512;

        // Every shipped table code with Steam's language names and Play's locales. `es` is neutral Spanish and
        // fills both Spanish variants; `pt` is Brazilian, so it is never offered as European Portuguese.
        private static readonly (string Code, string[] Steam, string[] Play)[] Languages =
        {
            ("en", new[] { "english" }, new[] { "en-US" }),
            ("ru", new[] { "russian" }, new[] { "ru-RU" }),
            ("de", new[] { "german" }, new[] { "de-DE" }),
            ("es", new[] { "spanish", "latam" }, new[] { "es-ES", "es-419" }),
            ("fr", new[] { "french" }, new[] { "fr-FR" }),
            ("ja", new[] { "japanese" }, new[] { "ja-JP" }),
            ("ko", new[] { "koreana" }, new[] { "ko-KR" }),
            ("pt", new[] { "brazilian" }, new[] { "pt-BR" }),
            ("zh", new[] { "schinese" }, new[] { "zh-CN" }),
            ("zh-Hant", new[] { "tchinese" }, new[] { "zh-TW" }),
        };

        [MenuItem("Tools/Achievements/Export Store Kit")]
        public static void Export()
        {
            var folder = EditorUtility.OpenFolderPanel("Export the achievements store kit", "", "");
            if (string.IsNullOrEmpty(folder)) return;

            // Optional: without Steam's own English file the kit has no tokens and writes no localization.
            var steamEnglish = EditorUtility.OpenFilePanel(
                "Steamworks' exported English localization (cancel to skip)", "", "vdf");
            ExportTo(folder, string.IsNullOrEmpty(steamEnglish) ? null : steamEnglish);
        }

        /// <summary> Writes the kit into <paramref name="folder"/>, which must lie outside Assets/. The Steam
        /// localization needs <paramref name="steamEnglishVdf"/>, Steamworks' own English export. </summary>
        public static void ExportTo(string folder, string steamEnglishVdf = null)
        {
            var assets = Path.GetFullPath(Application.dataPath);
            if (Path.GetFullPath(folder).StartsWith(assets, StringComparison.OrdinalIgnoreCase))
            {
                BHLogger.LogError("The store kit is never written inside Assets/", null, nameof(AchievementStoreExport));
                return;
            }

            var collection = LocalizationTable.Find();
            var set = AssetDatabase.LoadAssetAtPath<AchievementIconSet>(AchievementIconSetFiller.AssetPath);
            if (collection == null || set == null)
            {
                BHLogger.LogError("The string table or the icon set is missing", null, nameof(AchievementStoreExport));
                return;
            }

            var text = new TableText(collection);
            var catalog = AchievementCatalog.All;

            var steam = Directory.CreateDirectory(Path.Combine(folder, "steam")).FullName;
            var play = Directory.CreateDirectory(Path.Combine(folder, "play")).FullName;
            var problems = new List<string>();

            foreach (var definition in catalog)
            {
                if (!set.TryGet(definition.Id, out var sprite) || !TryReadSource(sprite, out var source))
                {
                    problems.Add($"{definition.Id}: no icon");
                    continue;
                }

                WritePng(Path.Combine(steam, definition.Id + ".png"), source, SteamIconSize, false);
                WritePng(Path.Combine(steam, definition.Id + "_locked.png"), source, SteamIconSize, true);
                WritePng(Path.Combine(play, definition.Id + ".png"), source, PlayIconSize, false);
                UnityEngine.Object.DestroyImmediate(source);
            }

            if (steamEnglishVdf != null)
                WriteSteamLocalization(steam, File.ReadAllText(steamEnglishVdf), catalog, text, problems);
            else problems.Add("no Steam English export given: no Steam localization written");
            WriteUtf8(Path.Combine(play, "AchievementsMetadata.csv"), PlayMetadata(catalog, text, problems));
            WriteUtf8(Path.Combine(play, "AchievementsLocalizations.csv"), PlayLocalizations(catalog, text, problems));
            WriteUtf8(Path.Combine(play, "AchievementsIconsMappings.csv"), PlayIcons(catalog, text));
            WriteUtf8(Path.Combine(folder, "catalog.json"), CatalogJson(catalog, text));

            var report = $"Achievements store kit: {catalog.Count} entries written to {folder}";
            if (problems.Count > 0)
                BHLogger.LogWarning(report + "; " + string.Join("; ", problems), null, nameof(AchievementStoreExport));
            else BHLogger.Log(report, null, nameof(AchievementStoreExport));
        }

        #region Steam

        // One file per Steam language, named as Steamworks names its own exports, so each uploads as is.
        private static void WriteSteamLocalization(string steam, string englishVdf,
            IReadOnlyList<AchievementDefinition> catalog, TableText text, List<string> problems)
        {
            var english = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var definition in catalog) english[definition.Id] = text.Get("en", definition.NameKey);

            var tokens = SteamAchievementTokens.Map(SteamAchievementTokens.ParseNames(englishVdf), english);
            foreach (var definition in catalog)
                if (!tokens.ContainsKey(definition.Id))
                    problems.Add($"{definition.Id}: not in the Steam export (create it, or match its English name)");

            foreach (var language in Languages)
            {
                var entries = new List<(string, string, string)>();
                foreach (var definition in catalog)
                    if (tokens.TryGetValue(definition.Id, out var token))
                        entries.Add((token, text.Get(language.Code, definition.NameKey),
                            text.Get(language.Code, definition.DescriptionKey)));

                foreach (var steamLanguage in language.Steam)
                    WriteUtf8(Path.Combine(steam, $"loc_{steamLanguage}.vdf"),
                        SteamAchievementTokens.Write(steamLanguage, entries));
            }
        }

        #endregion

        #region Google Play

        // No header row, no quoting: Play forbids a comma in Name and Description, so one is reported and
        // dropped rather than escaped. The English name is the import's key on every row.
        private static string PlayMetadata(IReadOnlyList<AchievementDefinition> catalog, TableText text,
            List<string> problems)
        {
            var csv = new StringBuilder();
            for (var i = 0; i < catalog.Count; i++)
            {
                var definition = catalog[i];
                csv.Append(Field(text.Get("en", definition.NameKey), definition.Id, problems)).Append(',')
                    .Append(Field(text.Get("en", definition.DescriptionKey), definition.Id, problems)).Append(',')
                    .Append("False,,").Append(definition.Hidden ? "Hidden" : "Revealed").Append(',')
                    .Append(definition.Points.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append('\n');
            }

            return csv.ToString();
        }

        private static string PlayLocalizations(IReadOnlyList<AchievementDefinition> catalog, TableText text,
            List<string> problems)
        {
            var csv = new StringBuilder();
            foreach (var language in Languages)
            {
                if (language.Code == "en") continue;

                foreach (var locale in language.Play)
                foreach (var definition in catalog)
                    csv.Append(Field(text.Get("en", definition.NameKey), definition.Id, problems)).Append(',')
                        .Append(Field(text.Get(language.Code, definition.NameKey), definition.Id, problems)).Append(',')
                        .Append(Field(text.Get(language.Code, definition.DescriptionKey), definition.Id, problems))
                        .Append(',').Append(locale).Append('\n');
            }

            return csv.ToString();
        }

        private static string PlayIcons(IReadOnlyList<AchievementDefinition> catalog, TableText text)
        {
            var csv = new StringBuilder();
            foreach (var definition in catalog)
                csv.Append(text.Get("en", definition.NameKey).Replace(",", string.Empty)).Append(',')
                    .Append(definition.Id).Append(".png\n");
            return csv.ToString();
        }

        private static string Field(string value, string id, List<string> problems)
        {
            if (value.IndexOf(',') < 0) return value;

            problems.Add($"{id}: a comma dropped from \"{value}\" for Play");
            return value.Replace(",", string.Empty);
        }

        #endregion

        #region Catalog

        private static string CatalogJson(IReadOnlyList<AchievementDefinition> catalog, TableText text)
        {
            var json = new StringBuilder("{\n  \"achievements\": [\n");
            for (var i = 0; i < catalog.Count; i++)
            {
                var d = catalog[i];
                json.Append("    {\n")
                    .Append($"      \"id\": {Quote(d.Id)},\n")
                    .Append($"      \"group\": {Quote(d.Group.ToString())},\n")
                    .Append($"      \"metric\": {Quote(d.Metric.ToString())},\n")
                    .Append($"      \"threshold\": {d.Threshold.ToString(CultureInfo.InvariantCulture)},\n")
                    .Append($"      \"hidden\": {(d.Hidden ? "true" : "false")},\n")
                    .Append($"      \"points\": {d.Points.ToString(CultureInfo.InvariantCulture)},\n")
                    .Append("      \"name\": ").Append(PerLanguage(text, d.NameKey)).Append(",\n")
                    .Append("      \"description\": ").Append(PerLanguage(text, d.DescriptionKey)).Append('\n')
                    .Append(i + 1 < catalog.Count ? "    },\n" : "    }\n");
            }

            return json.Append("  ]\n}\n").ToString();
        }

        private static string PerLanguage(TableText text, string key)
        {
            var parts = new List<string>();
            foreach (var language in Languages) parts.Add($"{Quote(language.Code)}: {Quote(text.Get(language.Code, key))}");
            return "{ " + string.Join(", ", parts) + " }";
        }

        private static string Quote(string value)
        {
            var builder = new StringBuilder("\"");
            foreach (var c in value)
            {
                switch (c)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\n': builder.Append("\\n"); break;
                    default:
                        if (c < ' ') builder.Append("\\u").Append(((int)c).ToString("x4"));
                        else builder.Append(c);
                        break;
                }
            }

            return builder.Append('"').ToString();
        }

        #endregion

        #region Files

        private static bool TryReadSource(Sprite sprite, out Texture2D source)
        {
            source = null;
            var path = AssetDatabase.GetAssetPath(sprite.texture);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;

            source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            return source.LoadImage(File.ReadAllBytes(path));
        }

        private static void WritePng(string path, Texture2D source, int size, bool desaturate)
        {
            var target = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Graphics.Blit(source, target);
            RenderTexture.active = target;

            // RGB24: Steam takes no alpha channel, and an icon is an opaque square everywhere.
            var result = new Texture2D(size, size, TextureFormat.RGB24, false);
            result.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);

            if (desaturate)
            {
                var pixels = result.GetPixels32();
                for (var i = 0; i < pixels.Length; i++)
                {
                    var p = pixels[i];
                    var grey = (byte)((p.r * 299 + p.g * 587 + p.b * 114) / 1000 / 2);
                    pixels[i] = new Color32(grey, grey, grey, 255);
                }

                result.SetPixels32(pixels);
            }

            File.WriteAllBytes(path, result.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(result);
        }

        private static void WriteUtf8(string path, string text) =>
            File.WriteAllText(path, text, new UTF8Encoding(false));

        #endregion

        /// <summary> One table value per language, read straight from the table assets. </summary>
        private sealed class TableText
        {
            private readonly StringTableCollection _collection;

            public TableText(StringTableCollection collection) => _collection = collection;

            public string Get(string code, string key)
            {
                var table = LocalizationTable.GetTable(_collection, code);
                var entry = table?.GetEntry(key);
                return entry == null || string.IsNullOrEmpty(entry.Value) ? key : entry.Value;
            }
        }
    }
}
