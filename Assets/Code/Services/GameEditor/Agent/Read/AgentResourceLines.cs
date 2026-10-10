using System.Collections.Generic;
using System.Linq;
using BH.SDK.Models;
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

        public static readonly IReadOnlyList<string> Kinds = new[] { Textures, Fonts, Audios, Prefabs, Themes, Effects };

        /// <summary> The lines of a kind, in id order; null for a kind that does not exist. </summary>
        public static List<string> Of(Level level, string kind)
        {
            var resources = level.Resources;
            switch (kind?.ToLowerInvariant())
            {
                case Textures:
                    return resources.Textures.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} {NameOf(p.Value)} {p.Value.Kind}").ToList();
                case Fonts:
                    return resources.Fonts.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} {NameOf(p.Value)}").ToList();
                case Audios:
                    return resources.Audios.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} {NameOf(p.Value)}").ToList();
                case Prefabs:
                    return resources.Prefabs.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} \"{p.Value.Root?.Name}\" objects:{p.Value.Objects.Count}").ToList();
                case Themes:
                    return resources.Themes.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} \"{p.Value.Name}\"").ToList();
                case Effects:
                    return resources.Effects.OrderBy(p => p.Key.value)
                        .Select(p => $"{p.Key.value} \"{p.Value.Name}\"").ToList();
                default:
                    return null;
            }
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
