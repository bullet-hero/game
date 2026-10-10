using System.Collections.Generic;
using System.Text;

namespace BH.Services.GameEditor.Models
{
    // The one place a session is named: the Prefab timeline breadcrumb and the toolbar status both
    // render this Chain. At depth one it equals the old single label, so the {0} strings are unchanged.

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
