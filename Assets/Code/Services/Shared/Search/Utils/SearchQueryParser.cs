using System;
using BH.Services.Shared.Search.Models;
using BH.SDK.Rules;

namespace BH.Services.Shared.Search.Utils
{
    // Typed text -> a SearchQuery, and nothing else: no collections are read, no services are
    // touched, so every rule below is decidable from the string alone and pinned by a test.
    //
    // THE DOMAIN PREFIXES ARE GONE, and the surface is what removed them: which half of the editor is
    // being searched is now which BUTTON was pressed, so ">" and "@" would have been a second way to
    // say something already said - and one that could contradict it, since a ">" typed into content
    // search meant "actually, commands". A prefix survives only where it says something the surface
    // does not: ":123" is a jump rather than a filter, and no button expresses it.
    //
    // The rule that used to matter most still holds for the inline tokens: a LOCK ONLY NARROWS. A
    // picker opens with its domain locked, and nothing an author types may widen it - the caller
    // asked for a ShapeId and would otherwise be handed something else.

    /// <summary> Parses the palette's input line into a SearchQuery. </summary>
    public static class SearchQueryParser
    {
        /// <summary>Leading character asking for a frame rather than for a search.</summary>
        public const char FrameJumpChar = ':';

        private const string TagToken = "tag:";
        private const char NegationChar = '!';

        /// <summary> What one input line asked for. </summary>
        public readonly struct Result
        {
            public readonly SearchQuery Query;

            /// <summary>Set when the line was ":123" - the author asked to go to a frame, not to search.</summary>
            public readonly int? FrameJump;

            public Result(SearchQuery query, int? frameJump)
            {
                Query = query;
                FrameJump = frameJump;
            }
        }

        /// <summary>
        /// Applies <paramref name="input"/> on top of <paramref name="baseQuery"/> - the caller's
        /// starting point, which carries the locks. Every rule here can only narrow those.
        /// </summary>
        public static Result Parse(string input, SearchQuery baseQuery)
        {
            var text = input ?? string.Empty;
            var query = baseQuery;
            int? frameJump = null;

            if (text.Length > 0 && text[0] == FrameJumpChar)
            {
                // ":123" is a jump, not a filter. ":" alone is an author mid-typing, not an error.
                var rest = text[1..].Trim();
                if (int.TryParse(rest, out var frame) && FrameRules.IsValidFrame(frame)) frameJump = frame;
                return new Result(query.WithText(string.Empty), frameJump);
            }

            query = ParseInlineTokens(text, query, out var remainingText);
            return new Result(query.WithText(remainingText), frameJump);
        }

        // Tokens are stripped from the text so they never reach the matcher - "tag:inactive" left in
        // place would go on to be matched against every title and find nothing.
        private static SearchQuery ParseInlineTokens(string text, SearchQuery query, out string remainingText)
        {
            var required = query.RequiredTags;
            var excluded = query.ExcludedTags;

            var builder = new System.Text.StringBuilder(text.Length);
            var start = 0;

            while (start < text.Length)
            {
                var end = text.IndexOf(' ', start);
                if (end < 0) end = text.Length;

                var token = text[start..end];
                if (!TryApplyToken(token, ref required, ref excluded))
                {
                    if (builder.Length > 0) builder.Append(' ');
                    builder.Append(token);
                }

                start = end + 1;
            }

            remainingText = builder.ToString();
            return query.WithTags(required, excluded);
        }

        private static bool TryApplyToken(string token, ref SearchTag required, ref SearchTag excluded)
        {
            if (token.Length == 0) return true; // collapse runs of spaces

            var negated = token[0] == NegationChar;
            var body = negated ? token[1..] : token;

            if (!body.StartsWith(TagToken, StringComparison.OrdinalIgnoreCase)) return false;
            if (!TryParseTag(body[TagToken.Length..], out var tag)) return false;

            if (negated) excluded |= tag;
            else required |= tag;
            return true;
        }

        // A switch rather than Enum.TryParse: no reflection, no allocation, and the vocabulary an
        // author may type stays a deliberate list instead of "whatever the enum happens to contain".

        /// <summary> The tag one "tag:xxx" token names. </summary>
        public static bool TryParseTag(string name, out SearchTag tag)
        {
            switch (name.ToLowerInvariant())
            {
                case "unused": tag = SearchTag.Unused; return true;
                case "inactive": tag = SearchTag.Inactive; return true;
                case "overrides": tag = SearchTag.HasOverrides; return true;
                case "opaque": tag = SearchTag.Opaque; return true;
                case "transparent": tag = SearchTag.Transparent; return true;
                case "disabled": tag = SearchTag.Disabled; return true;
                case "inframe": tag = SearchTag.InFrame; return true;
                case "placement": tag = SearchTag.Placement; return true;
                default: tag = SearchTag.None; return false;
            }
        }
    }
}
