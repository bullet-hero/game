using System.Text;
using BH.Services.GameEditor.Models.Search;

namespace BH.Services.GameEditor.Utils
{
    // Turns a match mask into the rich text a Label draws. Pure and Unity-free, so what a highlight
    // looks like is decided by a test rather than by looking at the screen.
    //
    // Bold rather than a colour, deliberately. The editor ships a light and a dark stylesheet and a
    // per-level theme on top; a colour hardcoded here is legible in one of those and invisible in
    // another, while weight reads the same against every background.
    //
    // The input is escaped as it goes: a level's object names are author data and may legitimately
    // contain '<', which UI Toolkit would otherwise eat as the start of a tag - a name like "<boss>"
    // would render as nothing at all.

    /// <summary> Builds the rich-text form of a title with its matched characters emphasised. </summary>
    public static class SearchHighlight
    {
        private const string OpenTag = "<b>";
        private const string CloseTag = "</b>";

        /// <summary>
        /// <paramref name="title"/> with every highlighted run wrapped in bold, and every literal
        /// '&lt;' escaped so an author's own angle bracket is not read as markup.
        /// </summary>
        public static string Build(string title, in SearchMatchRanges ranges)
        {
            if (string.IsNullOrEmpty(title)) return string.Empty;
            if (ranges.IsEmpty) return Escape(title);

            var builder = new StringBuilder(title.Length + 16);
            var inside = false;

            for (var i = 0; i < title.Length; i++)
            {
                var highlighted = ranges.IsHighlighted(i);

                if (highlighted && !inside) builder.Append(OpenTag);
                else if (!highlighted && inside) builder.Append(CloseTag);
                inside = highlighted;

                Append(builder, title[i]);
            }

            if (inside) builder.Append(CloseTag);
            return builder.ToString();
        }

        /// <summary> The same escaping, for a string with nothing to emphasise. </summary>
        public static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (text.IndexOf('<') < 0) return text;

            var builder = new StringBuilder(text.Length + 8);
            for (var i = 0; i < text.Length; i++) Append(builder, text[i]);
            return builder.ToString();
        }

        private static void Append(StringBuilder builder, char character)
        {
            if (character == '<') builder.Append("<noparse><</noparse>");
            else builder.Append(character);
        }
    }
}
