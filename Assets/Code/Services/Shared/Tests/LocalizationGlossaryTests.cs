using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BH.Services.Editor.Localization;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // Locks the `strict` rows of DocsPublic/game/<locale>-glossary.md; presence only, empty values skipped.

    [TestFixture]
    public class LocalizationGlossaryTests
    {
        private const string SourceLocale = "en";
        private const string Strict = "strict";
        private const int ListedProblems = 20;

        // A key whose English uses a strict term's WORD for something else - "frame" as the verb
        // that fits the view to a selection. The reason is in the English, so it holds for every locale.
        private static readonly HashSet<string> Exempt = new()
        {
            "field_common_mix-level", // an audio mix level, kept in English like ru keeps it
            "settings_level-settings_quot-level-quot-file-format", // "level" is the file's name
            "settings_editor-settings_quot-level-quot-file-format", // same
            "editor_inspector-audio-volume_tooltip", // "level" is loudness
            "settings_keybindings_editor_multi_select", // "modifier" is a held keyboard key
            "settings_keybindings_timeline_pan_modifier", // same
            "settings_keybindings_timeline_zoom_modifier", // same
            "editor_camera_tooltip", // "frame" is the verb that fits the view
            "editor_beat-tap_tooltip", // "track" is the song, ru says "трек"
            "editor_beat-toggle-play_tooltip", // same
            "editor_beat-window_fit-none", // same
            "editor_beat_no-tempo", // same
            "level_resources_texture-kind", // "seeds" is the verb "sets the initial values"
            "hint_gen_level_audio_file_body", // "track" is the song
            "hint_settings_interface-open-menu-on-lose", // "eases" is slowing down, not a keyframe ease
            "hint_settings_interface-screen-orientation", // "frame" is the picture's outline
            "hint_sandbox_game-free-camera", // "frame" is the camera's viewfinder
            "hint_settings_graphics-colliders-mode-background", // "frame" is the camera's picture outline
            "hint_editor_prefab-mode_body", // "8 levels" is nesting depth
            "hint_menu_level-bot_body", // "beats a bot" is the verb "defeats"
            "hint_editor_inspector-effect_angle-type", // "sub-object" is a variant's data block
            "hint_editor_inspector-effect_color-type", // same
            "hint_editor_inspector-effect_scale-type", // same
            "hint_editor_inspector_collider-id_body", // "collections" are the two sets of shapes, not a resource collection
        };

        // A whole family whose English uses ONE term's word in its own sense, so listing every key
        // would only hide the reason: the audio-effect hints talk about signal level.
        private static readonly (string KeyPrefix, string Term)[] ExemptFamilies =
        {
            ("hint_editor_inspector-audio_", "Level"),
            // The validation rules over a list or a dictionary: a data-structure collection (集合).
            ("rule_collection_", "Collection"),
        };

        private static readonly Regex Tag = new(@"<[^>]*>", RegexOptions.Compiled);

        [TestCase("zh")]
        [TestCase("ja")]
        [TestCase("ko")]
        [TestCase("es")]
        [TestCase("pt")]
        [TestCase("de")]
        [TestCase("fr")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryValue_UsesTheStrictTerms(string locale)
        {
            var glossaryPath = $"{StringsSync.Folder}/{locale}-glossary.md";
            Assert.IsTrue(File.Exists(glossaryPath), $"{glossaryPath} is missing - is DocsPublic checked out?");

            var terms = ReadStrictTerms(File.ReadAllLines(glossaryPath));
            Assert.IsNotEmpty(terms, $"{glossaryPath} has no strict rows - the table did not parse.");

            var english = StringsSync.ReadFile(StringsSync.PathOf(SourceLocale));
            var translated = StringsSync.ReadFile(StringsSync.PathOf(locale));
            var problems = new List<string>();

            foreach (var (key, value) in translated)
            {
                if (string.IsNullOrEmpty(value) || Exempt.Contains(key)) continue;
                if (!english.TryGetValue(key, out var source)) continue;

                var plainSource = Tag.Replace(source, " ");
                var plainValue = Tag.Replace(value, " ");

                foreach (var (term, pattern, translation) in terms)
                {
                    if (!pattern.IsMatch(plainSource)) continue;
                    if (ExemptFamilies.Any(e => e.Term == term && key.StartsWith(e.KeyPrefix,
                            System.StringComparison.Ordinal))) continue;
                    if (plainValue.IndexOf(translation, System.StringComparison.OrdinalIgnoreCase) >= 0) continue;

                    problems.Add($"{key}: en has '{term}', {locale} lacks '{translation}'");
                }
            }

            Assert.IsEmpty(problems,
                $"{problems.Count} {locale} value(s) do not use the term base ({glossaryPath}):\n" +
                string.Join("\n", problems.Take(ListedProblems)) +
                (problems.Count > ListedProblems ? "\n..." : string.Empty));
        }

        /// <summary> The `strict` rows of the glossary's one table, each as a whole-word,
        /// case-insensitive pattern that also takes an English plural. </summary>
        private static List<(string Term, Regex Pattern, string Translation)> ReadStrictTerms(
            IEnumerable<string> lines)
        {
            var terms = new List<(string, Regex, string)>();
            foreach (var line in lines)
            {
                if (!line.StartsWith("|")) continue;

                var cells = line.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray();
                if (cells.Length < 3 || cells[2] != Strict) continue;
                if (cells[0].Length == 0 || cells[1].Length == 0) continue;

                var pattern = new Regex(@"(?<![A-Za-z0-9])" + Regex.Escape(cells[0]) + @"(?:s|es)?(?![A-Za-z0-9])",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled);
                terms.Add((cells[0], pattern, cells[1]));
            }

            return terms;
        }
    }
}