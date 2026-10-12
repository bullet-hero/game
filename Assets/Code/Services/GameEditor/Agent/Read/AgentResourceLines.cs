using System.Collections.Generic;
using System.Linq;
using BH.Core;
using BH.GameEditor.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Models.Values;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> One text line per resource of a kind: its id, a name a person would recognise, and whose it
    /// is - <c>level</c> (it travels with the level) or <c>game</c> (a preset, usable as it is). </summary>
    public static class AgentResourceLines
    {
        public const string Textures = "textures";
        public const string Fonts = "fonts";
        public const string Audios = "audios";
        public const string Prefabs = "prefabs";
        public const string Themes = "themes";
        public const string Effects = "effects";

        public static readonly IReadOnlyList<string>
            Kinds = new[] { Textures, Fonts, Audios, Prefabs, Themes, Effects };

        /// <summary> The game's preset effects, id and name; empty without the game's resources. </summary>
        public static IReadOnlyList<KeyValuePair<EffectId, string>> GameEffects(GameResources game)
            => game == null
                ? new List<KeyValuePair<EffectId, string>>()
                : game.EffectDataPresets.Where(p => p != null)
                    .Select(p => new KeyValuePair<EffectId, string>(p.EffectId, p.name)).ToList();

        /// <summary> The game's preset themes, id and name, and each one's palette. </summary>
        public static IReadOnlyList<KeyValuePair<ThemeId, string>> GameThemes(GameResources game,
            out IReadOnlyDictionary<ThemeId, Color4Value[]> matrices)
        {
            var palettes = new Dictionary<ThemeId, Color4Value[]>();
            matrices = palettes;
            if (game == null) return new List<KeyValuePair<ThemeId, string>>();

            var themes = new List<KeyValuePair<ThemeId, string>>();
            foreach (var preset in game.ThemeMatrixPresets)
            {
                if (preset == null) continue;
                themes.Add(new KeyValuePair<ThemeId, string>(preset.ThemeId, preset.name));
                palettes[preset.ThemeId] = (preset.Matrix ?? new Unity.Mathematics.float4[0])
                    .Select(c => new Color4Value(c.x, c.y, c.z, c.w)).ToArray();
            }

            return themes;
        }

        /// <summary> The game's preset fonts, id and name. </summary>
        public static IReadOnlyList<KeyValuePair<FontResourceId, string>> GameFonts(GameResources game)
            => game == null
                ? new List<KeyValuePair<FontResourceId, string>>()
                : game.FontPresets.Where(p => p != null)
                    .Select(p => new KeyValuePair<FontResourceId, string>(p.FontResourceId, p.name)).ToList();

        /// <summary> The game's preset sounds, id and name. </summary>
        public static IReadOnlyList<KeyValuePair<AudioResourceId, string>> GameAudios(GameResources game)
            => game == null
                ? new List<KeyValuePair<AudioResourceId, string>>()
                : game.AudioPresets.Where(p => p != null)
                    .Select(p => new KeyValuePair<AudioResourceId, string>(p.AudioResourceId, p.name)).ToList();

        /// <summary> The lines of a kind, in id order, the level's own first and then the game's presets;
        /// null for a kind that does not exist. </summary>
        public static List<string> Of(Level level, string kind, GameResources game = null)
        {
            var resources = level.Resources;
            switch (Normalize(kind))
            {
                case Textures:
                    return resources.Textures.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} \"{NameOf(p.Value)}\" level {p.Value.Kind}").ToList();
                case Fonts:
                    return resources.Fonts.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} \"{NameOf(p.Value)}\" level")
                        .Concat(GameFonts(game).Select(p => $"{p.Key.value} \"{AgentStepContext.PresetName(p.Value)}\" game"))
                        .ToList();
                case Audios:
                    return resources.Audios.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} \"{NameOf(p.Value)}\" level")
                        .Concat(GameAudios(game).Select(p => $"{p.Key.value} \"{AgentStepContext.PresetName(p.Value)}\" game sound"))
                        .ToList();
                case Prefabs:
                    return resources.Prefabs.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} \"{p.Value.Root?.Name}\" level objects:{p.Value.Objects.Count}")
                        .ToList();
                case Themes:
                    return resources.Themes.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} \"{p.Value.Name}\" level")
                        .Concat(GameThemes(game, out _).Select(p => $"{p.Key.value} \"{AgentStepContext.PresetName(p.Value)}\" game"))
                        .ToList();
                case Effects:
                    return resources.Effects.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} \"{p.Value.Name}\" level")
                        .Concat(GameEffects(game).Select(p => $"{p.Key.value} \"{AgentStepContext.PresetName(p.Value)}\" game"))
                        .ToList();
                default:
                    return null;
            }
        }

        /// <summary> The kind in its plural form, so <c>resource_import</c>'s singular names work here too.
        /// </summary>
        public static string Normalize(string kind)
        {
            var lower = kind?.Trim().ToLowerInvariant();
            if (lower == null || Kinds.Contains(lower)) return lower;
            return Kinds.Contains(lower + "s") ? lower + "s" : lower;
        }

        // The file name of the first source, which is what the author sees in the resource list.
        private static string NameOf(Resource resource)
        {
            var name = Steps.ShapeStep.FileName(resource);
            return name.Length == 0 ? "(no source)" : name;
        }
    }
}