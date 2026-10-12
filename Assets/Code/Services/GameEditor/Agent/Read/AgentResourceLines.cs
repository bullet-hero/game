using System.Collections.Generic;
using System.Linq;
using BH.Core;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Resources;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> One text line per resource of a kind: its id and a name a person would recognise. </summary>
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

        /// <summary> The lines of a kind, in id order, the level's own first and then the game's presets
        /// (marked <c>game</c>: usable as they are, nothing to import); null for a kind that does not exist.
        /// </summary>
        public static List<string> Of(Level level, string kind, GameResources game = null)
        {
            var resources = level.Resources;
            switch (Normalize(kind))
            {
                case Textures:
                    return resources.Textures.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} {NameOf(p.Value)} {p.Value.Kind}").ToList();
                case Fonts:
                    return resources.Fonts.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} {NameOf(p.Value)}")
                        .Concat(game == null
                            ? Enumerable.Empty<string>()
                            : game.FontPresets.Where(p => p != null)
                                .Select(p => $"{p.FontResourceId.value} \"{p.name}\" game"))
                        .ToList();
                case Audios:
                    return resources.Audios.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} {NameOf(p.Value)}")
                        .Concat(game == null
                            ? Enumerable.Empty<string>()
                            : game.AudioPresets.Where(p => p != null)
                                .Select(p => $"{p.AudioResourceId.value} \"{p.name}\" game"))
                        .ToList();
                case Prefabs:
                    return resources.Prefabs.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} \"{p.Value.Root?.Name}\" objects:{p.Value.Objects.Count}")
                        .ToList();
                case Themes:
                    return resources.Themes.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} \"{p.Value.Name}\"")
                        .Concat(game == null
                            ? Enumerable.Empty<string>()
                            : game.ThemeMatrixPresets.Where(p => p != null)
                                .Select(p => $"{p.ThemeId.value} \"{p.name}\" game"))
                        .ToList();
                case Effects:
                    return resources.Effects.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} \"{p.Value.Name}\"")
                        .Concat(GameEffects(game).Select(p => $"{p.Key.value} \"{p.Value}\" game"))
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
            if (resource.Sources == null || resource.Sources.Count == 0) return "(no source)";

            var uri = resource.Sources[0].Uri ?? string.Empty;
            var cut = uri.LastIndexOfAny(new[] { '/', '\\' });
            return cut >= 0 ? uri.Substring(cut + 1) : uri;
        }
    }
}