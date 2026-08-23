using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;

namespace BH.Services.Editor.Localization
{
    // ONE FILE DECIDES EVERY TERM, and this is what makes that true rather than aspirational.
    // `Terms.tsv` beside this class holds one row per term - its English, its Russian, a line of
    // what it means, and the spellings it must no longer be written as. Two menu items read it:
    //
    // - Rebuild Glossary writes the term rows into `term_glossary_<id>` entries and REGENERATES
    //   the `guide_reference_glossary` article out of them, so the list a player reads is never
    //   edited by hand and can never drift from the terms themselves. `GuideCatalog` lists that
    //   article in its Reference section and writes only its one-line summary.
    // - Audit Terms scans every entry in the table for a spelling the file says is wrong, and
    //   reports where. Correcting a term is therefore one edit here plus one report to work through,
    //   instead of a search across 1600 entries in two languages.
    //
    // IT REPORTS AND NEVER REWRITES the offending entries, for the reason every other tool in this
    // folder gives: a term inside a sentence declines, and Russian declines it differently by case -
    // "сегмент ритма", "сегмента ритма", "сегменту ритма". A machine that substituted the nominative
    // into all three would produce text no translator wrote and nobody proofread. The audit finds
    // them; a human fixes them.
    //
    // The glossary body is a SMART-FORMAT-FREE plain string on purpose: it is built here out of the
    // rows, so there is nothing to resolve at runtime and nothing that can fail to resolve.

    /// <summary> The project's terms: one file, the glossary it generates, and the audit it drives. </summary>
    public static class GlossaryTool
    {
        private const string TermsFile = "Assets/Code/Services/Editor/Localization/Terms.tsv";

        // The glossary is a GUIDE ARTICLE, not a contextual hint, and the key says so. It used to
        // be `hint_editor_glossary` back when the Guidelines tab listed every window hint in the
        // table - nothing else ever opened it, no `?` button anywhere carries it, and once that
        // derived list was replaced by `GuideCatalog` the old key had no declarer at all.

        /// <summary> The glossary article's own key. Its `_header`/`_body` pair is generated here,
        /// its `_summary` is written by hand like every other article's. </summary>
        public const string GlossaryKey = "guide_reference_glossary";

        // `term_glossary_<id>`, not `term_<id>`: the project's key grammar wants at least three
        // segments, and a two-segment key would be the one entry in the table breaking the rule
        // every other key is checked against.

        /// <summary> Term entries live under this prefix, so the audit can tell one from ordinary
        /// text and skip it. </summary>
        public const string TermPrefix = "term_glossary_";

        private const string English = "en";
        private const string Russian = "ru";

        [MenuItem("Tools/Localization/Rebuild Glossary")]
        public static void RebuildGlossary()
        {
            var collection = LocalizationTable.Find();
            if (collection == null) return;

            var terms = ReadTerms(out var errors);
            if (terms.Count == 0)
            {
                LocalizationReport.Write("glossary.txt", $"No terms read from {TermsFile}.",
                    new StringBuilder(), true);
                return;
            }

            var written = new List<string>();
            foreach (var term in terms)
            {
                var id = LocalizationTable.GetOrAddEntry(collection, TermPrefix + term.Id);
                LocalizationTable.SetValue(collection, id, English, term.English);
                LocalizationTable.SetValue(collection, id, Russian, term.Russian);
                written.Add($"{TermPrefix}{term.Id} = \"{term.English}\" / \"{term.Russian}\"");
            }

            var header = LocalizationTable.GetOrAddEntry(collection,
                LocalizationKeyFormatHeader(GlossaryKey));
            LocalizationTable.SetValue(collection, header, English, "Glossary");
            LocalizationTable.SetValue(collection, header, Russian, "Словарь терминов");

            var body = LocalizationTable.GetOrAddEntry(collection,
                LocalizationKeyFormatBody(GlossaryKey));
            LocalizationTable.SetValue(collection, body, English, BuildBody(terms, English));
            LocalizationTable.SetValue(collection, body, Russian, BuildBody(terms, Russian));

            LocalizationTable.Save(collection);

            var report = new StringBuilder();
            LocalizationReport.Section(report, "TERMS WRITTEN", written);
            LocalizationReport.Section(report, "FILE ERRORS (row ignored)", errors);
            LocalizationReport.Write("glossary.txt",
                $"{terms.Count} terms written, glossary rebuilt in 2 languages.", report,
                errors.Count > 0);
        }

        // The other half: the terms file says what a word must NOT be, and this says where it still
        // is. Both languages are scanned in one pass, since a wrong spelling in either is the same
        // defect.
        [MenuItem("Tools/Localization/Audit Terms")]
        public static void AuditTerms()
        {
            var collection = LocalizationTable.Find();
            if (collection == null) return;

            var terms = ReadTerms(out _);
            var findings = new List<string>();

            foreach (var locale in new[] { English, Russian })
            {
                var table = LocalizationTable.GetTable(collection, locale);
                if (table == null) continue;

                foreach (var entry in table.Values)
                {
                    var key = entry.SharedEntry?.Key;
                    if (string.IsNullOrEmpty(key) || key.StartsWith(TermPrefix, StringComparison.Ordinal)) continue;

                    var value = entry.Value;
                    if (string.IsNullOrEmpty(value)) continue;

                    foreach (var term in terms)
                    foreach (var wrong in term.Wrong)
                    {
                        if (!ContainsWord(value, wrong)) continue;
                        findings.Add($"[{locale}] {key} - \"{wrong}\" should be " +
                                     $"\"{(locale == Russian ? term.Russian : term.English)}\"");
                    }
                }
            }

            findings.Sort(StringComparer.Ordinal);

            var report = new StringBuilder();
            LocalizationReport.Section(report, "ENTRIES STILL USING A RETIRED SPELLING", findings);
            LocalizationReport.Write("audit-terms.txt",
                $"{terms.Count} terms checked, {findings.Count} entries to fix.", report,
                findings.Count > 0);
        }

        // MATCHED AT A WORD START, never as a bare substring, and the difference is nine findings out
        // of ten: «бит» sits inside «орбитальная», «убить», «битые» and «побиты», so a substring
        // search reported four unrelated sentences per real one and the report stopped being read.
        // The tail is left open on purpose - Russian declines, so «отбивк» has to catch «отбивка»,
        // «отбивку» and «отбивкой» from one row. That is what makes a `wrong` entry a STEM: it must
        // be long enough that no other word begins with it.
        private static bool ContainsWord(string value, string wrong)
        {
            var from = 0;
            while (true)
            {
                var at = value.IndexOf(wrong, from, StringComparison.OrdinalIgnoreCase);
                if (at < 0) return false;

                // A letter or a digit in front means this is the middle of a longer word.
                if (at == 0 || !char.IsLetterOrDigit(value[at - 1])) return true;
                from = at + 1;
            }
        }

        // One blank line between terms and the term itself in bold - the same shape every other
        // window hint's body has, so the glossary reads like the rest of them rather than like a
        // generated table.
        //
        // The separator is a SPACED HYPHEN and not an em dash, because this text is published under
        // the project author's own name and their house style (docs/skills/kostya-churakov-style)
        // rejects the em dash outright. A generator emitting one would reintroduce it on every
        // rebuild, which is exactly the drift the generated glossary exists to avoid.
        private static string BuildBody(List<Term> terms, string locale)
        {
            var builder = new StringBuilder(terms.Count * 120);
            foreach (var term in terms)
            {
                if (builder.Length > 0) builder.Append('\n').Append('\n');
                builder.Append("<b>")
                    .Append(locale == Russian ? term.Russian : term.English)
                    .Append("</b> - ")
                    .Append(locale == Russian ? term.RussianNote : term.EnglishNote);
            }

            return builder.ToString();
        }

        private static List<Term> ReadTerms(out List<string> errors)
        {
            var terms = new List<Term>();
            errors = new List<string>();

            if (!File.Exists(TermsFile))
            {
                errors.Add($"{TermsFile} does not exist.");
                return terms;
            }

            var line = 0;
            foreach (var raw in File.ReadAllLines(TermsFile))
            {
                line++;
                if (raw.Length == 0 || raw[0] == '#') continue;

                var parts = raw.Split('\t');
                if (parts.Length < 5)
                {
                    errors.Add($"line {line}: needs at least 5 columns, has {parts.Length}");
                    continue;
                }

                var wrong = new List<string>();
                if (parts.Length > 5)
                {
                    foreach (var piece in parts[5].Split(','))
                    {
                        var trimmed = piece.Trim();
                        if (trimmed.Length > 0) wrong.Add(trimmed);
                    }
                }

                terms.Add(new Term(parts[0].Trim(), parts[1].Trim(), parts[2].Trim(),
                    parts[3].Trim(), parts[4].Trim(), wrong));
            }

            return terms;
        }

        private static string LocalizationKeyFormatHeader(string key)
            => BH.Shared.Utils.LocalizationKeyFormat.Header(key);

        private static string LocalizationKeyFormatBody(string key)
            => BH.Shared.Utils.LocalizationKeyFormat.Body(key);

        private readonly struct Term
        {
            public readonly string Id;
            public readonly string English;
            public readonly string Russian;
            public readonly string EnglishNote;
            public readonly string RussianNote;
            public readonly IReadOnlyList<string> Wrong;

            public Term(string id, string english, string russian, string englishNote,
                string russianNote, IReadOnlyList<string> wrong)
            {
                Id = id;
                English = english;
                Russian = russian;
                EnglishNote = englishNote;
                RussianNote = russianNote;
                Wrong = wrong;
            }
        }
    }
}