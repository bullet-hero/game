using System.Collections.Generic;
using System.Text;

namespace BH.Services.GameEditor.Models
{
    // THE ONE PLACE A SESSION IS NAMED, because two surfaces name it and must not diverge: the
    // Prefab timeline's own breadcrumb and the main toolbar's Prefab Mode status. Both took the same
    // fallback expression by copy before sessions could nest, and both now have a CHAIN to render
    // rather than a name.
    //
    // At depth one Chain returns exactly what those labels showed before, so the localized strings
    // keep their single {0} and no key changed when nesting landed.

    /// <summary> What an open Prefab Mode session is called, and what a stack of them reads as. </summary>
    public static class PrefabModeNames
    {
        /// <summary> Between two templates in a chain. </summary>
        public const string Separator = " › ";

        /// <summary> A template's own name, falling back to its id - a template the author never
        /// renamed has an empty root name and still has to be identifiable. </summary>
        public static string NameOf(PrefabModeFrame frame)
        {
            if (frame == null) return string.Empty;

            var name = frame.Prefab?.Root?.Name;
            return string.IsNullOrEmpty(name) ? frame.PrefabId.ToString() : name;
        }

        /// <summary> The open templates as one label, outermost first. </summary>
        public static string Chain(IReadOnlyList<PrefabModeFrame> frames)
        {
            if (frames == null || frames.Count == 0) return string.Empty;
            if (frames.Count == 1) return NameOf(frames[0]);

            var builder = new StringBuilder();
            for (var i = 0; i < frames.Count; i++)
            {
                if (i > 0) builder.Append(Separator);
                builder.Append(NameOf(frames[i]));
            }

            return builder.ToString();
        }
    }
}
