using System;
using System.Collections.Generic;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;

namespace BH.Services.GameEditor.Services
{
    // WHICH LANGUAGE A WORKSHOP ITEM'S TITLE AND DESCRIPTION GO UP IN. A level's name is an IString
    // that may carry one text per language, and a Workshop item takes one; resolving it through the
    // language on screen (what the first uploads did) put a Russian title on an item the whole Steam
    // Community browses. The order is decided by the author's setting and walked step by step: the
    // setting's first language (English by default, or the device's), then the author's own (the
    // language the editor is being used in), then English, then whatever language was written first.
    // Every step that finds nothing says why, so a surprising title can be explained.
    //
    // Steam could take one text per language (ISteamUGC::SetItemUpdateLanguage); that is a separate
    // decision, and this picks the one text the item shows by default.

    /// <summary> Picks the language a Workshop item's text is published in. </summary>
    public static class WorkshopText
    {
        public const string English = "en";

        /// <summary> The languages to try, in order, without repeats or blanks. </summary>
        public static List<string> Order(string first, string author)
        {
            var order = new List<string>();
            foreach (var code in new[] { first, author, English })
                if (!string.IsNullOrWhiteSpace(code) && !order.Exists(c => SameLanguage(c, code)))
                    order.Add(code);
            return order;
        }

        /// <summary> The text of <paramref name="value"/> in the first language of
        /// <paramref name="order"/> it has. <paramref name="language"/> is the code taken, or null for
        /// a text that is not localized at all. Why each earlier step was passed over goes into
        /// <paramref name="notes"/>. </summary>
        public static string Pick(IString value, IReadOnlyList<string> order, out string language, List<string> notes)
        {
            language = null;
            switch (value)
            {
                case null:
                    notes?.Add("no text at all");
                    return string.Empty;

                case StringValue plain:
                    notes?.Add("not localized, taken as written");
                    return plain.Value ?? string.Empty;

                case StringLocalized localized:
                {
                    var strings = localized.Strings;
                    if (strings == null || strings.Count == 0)
                    {
                        notes?.Add("no language written");
                        return string.Empty;
                    }

                    foreach (var code in order)
                    {
                        foreach (var entry in strings)
                        {
                            if (entry == null || string.IsNullOrWhiteSpace(entry.Value)) continue;
                            if (!SameLanguage(entry.LanguageCode, code)) continue;
                            language = entry.LanguageCode;
                            return entry.Value;
                        }
                        notes?.Add($"no '{code}'");
                    }

                    foreach (var entry in strings)
                    {
                        if (entry == null || string.IsNullOrWhiteSpace(entry.Value)) continue;
                        language = entry.LanguageCode;
                        notes?.Add($"fell back to '{entry.LanguageCode}', the first language written");
                        return entry.Value;
                    }

                    notes?.Add("every language is empty");
                    return string.Empty;
                }

                default:
                    notes?.Add($"unknown text kind {value.GetType().Name}");
                    return string.Empty;
            }
        }

        /// <summary> Two codes name the same language when they are equal or share their base: "pt"
        /// and "pt-BR", "zh" and "zh-Hans". </summary>
        public static bool SameLanguage(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            return string.Equals(Base(a), Base(b), StringComparison.OrdinalIgnoreCase);
        }

        private static string Base(string code)
        {
            var cut = code.IndexOf('-');
            return cut > 0 ? code.Substring(0, cut) : code;
        }
    }
}
