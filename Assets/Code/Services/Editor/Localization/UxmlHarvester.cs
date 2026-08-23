using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BH.Shared.Utils;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;

namespace BH.Services.Editor.Localization
{
    // ~900 authored `text=` / `label=` / `title=` / `tooltip=` attributes across 67 files, of which
    // 78 were bound. Doing that by hand is the whole reason this exists, and the reason it is TWO
    // steps rather than one:
    //
    //   Report  - reads every file, proposes a key per attribute, writes a TSV and touches nothing.
    //   Apply   - reads THAT TSV back, creates the entries and rewrites the markup.
    //
    // The file between them is not ceremony. A proposed key is a guess from an element's name and
    // its text, and a bad key is permanent in a way a bad translation is not: it reaches the sheet,
    // the translators and every future grep. Editing a column in a TSV is how a human fixes 40 of
    // them in a minute; deleting a row is how a human says "not this one".
    //
    // The markup is rewritten with a REGEX rather than an XML DOM, and that is deliberate too. UI
    // Builder owns these files and rewrites them wholesale whenever the author opens one; a DOM
    // round trip would reformat every line it did not touch, and the diff of a harvest would become
    // unreadable exactly when it most needs reading. The rewrite therefore inserts the smallest
    // possible fragment and leaves every other byte alone.

    /// <summary> Finds unbound text in UXML, proposes keys, and binds them. </summary>
    public static class UxmlHarvester
    {
        private const string UxmlRoot = "Assets/UI Toolkit";
        private const string ReportName = "harvest-uxml.tsv";
        private const string TableGuid = "e8e08775e57045841a1ff26de2b75100";

        // Attributes whose value is text a player reads, mapped to the C# property a binding names.
        // `placeholder-text` is the one whose UXML name and property name differ, and getting it
        // wrong is not theoretical: AttributeValue used to match `text` with `\b`, which fires
        // between the hyphen and the word, so every TextField's PLACEHOLDER was harvested as its
        // `text` - and a binding on `text` writes the field's VALUE. Twenty-seven fields had the
        // level's own name, description and urls overwritten with "Enter name..." on every language
        // change until it was found.
        private static readonly (string Attribute, string Property)[] Attributes =
        {
            ("text", "text"), ("label", "label"), ("title", "title"), ("tooltip", "tooltip"),
            ("placeholder-text", "placeholderText"),
        };

        // A row template keeps design-time dummy text ("Label", "id=12", "Track_10") that the view
        // fills at runtime. Binding it would repaint the placeholder over the data, so the element
        // says so with a class and both this and the coverage test skip it. Read with a plain
        // substring check, never matched by USS - the same shape `safe-area-bleed` has.
        private const string RuntimeTextClass = "runtime-text";

        // Reference.uxml is a UI Builder scratch file that ships to nobody. The Controls panels were
        // held out while the keybindings work owned that screen and are harvested now.
        private static readonly string[] SkippedPaths = { "/Reference.uxml" };

        private static readonly Regex ElementPattern = new(
            @"<(?<tag>[\w.:]+)(?<attrs>[^>]*?)(?<selfClose>/?)>",
            RegexOptions.Compiled);

        private static readonly Regex NamePattern = new(
            @"\bname\s*=\s*""(?<name>[^""]*)""",
            RegexOptions.Compiled);

        [MenuItem("Tools/Localization/Harvest UXML - Report")]
        public static void Report()
        {
            var rows = Collect();

            var body = new StringBuilder();
            body.AppendLine("# file\tline\ttag\tproperty\tkey\ttext");
            body.AppendLine("# Edit the KEY column or delete a row, then run 'Harvest UXML - Apply Report'.");
            foreach (var row in rows)
                body.AppendLine($"{row.File}\t{row.Line}\t{row.Tag}\t{row.Property}\t{row.Key}\t{Escape(row.Text)}");

            var duplicates = CountDuplicateKeys(rows);
            LocalizationReport.Write(ReportName,
                $"{rows.Count} unbound attributes across {CountFiles(rows)} uxml files, " +
                $"{duplicates} proposed keys collide - fix those before applying.", body, duplicates > 0);
        }

        // Apply reads the report rather than re-scanning, so what a human approved is exactly what
        // is written. A row whose file has changed since the report is skipped by anchor mismatch
        // rather than by line number, which is what makes the report survive an edit elsewhere in
        // the same file.
        [MenuItem("Tools/Localization/Harvest UXML - Apply Report")]
        public static void Apply()
        {
            var path = $"{LocalizationReport.Directory}/{ReportName}";
            if (!File.Exists(path))
            {
                Debug.LogError($"[Localization] No report at '{path}'. Run 'Harvest UXML - Report' first.");
                return;
            }

            var collection = LocalizationTable.Find();
            if (collection == null) return;

            var rows = ReadReport(path, out var rejected);
            if (rows.Count == 0)
            {
                Debug.LogWarning($"[Localization] '{path}' carries no usable rows.");
                return;
            }

            var applied = 0;
            var skipped = new List<string>(rejected);

            foreach (var group in GroupByFile(rows))
            {
                var text = File.ReadAllText(group.Key);
                var elements = new List<Match>();
                foreach (Match match in ElementPattern.Matches(text)) elements.Add(match);

                // Rows are grouped BY ELEMENT before anything is written, and that grouping is the
                // whole correctness of this pass: a Button with both `text` and `tooltip` is two
                // rows landing on ONE element, and writing them independently inserts two <Bindings>
                // blocks at the same offset - which is exactly how the first run produced eight
                // files with duplicated closing tags. One element gets one block, however many
                // properties it carries.
                var byElement = new Dictionary<int, List<(Row Row, long Id)>>();

                // What a row has already claimed, so several identical elements in one file take one
                // row each instead of the first one taking all of them. Keyed by element AND
                // property: one Button legitimately carries both a `text` row and a `tooltip` row,
                // and refusing the second would send it looking for another element or drop it.
                var claimed = new HashSet<(int Element, string Property)>();

                foreach (var row in group.Value)
                {
                    if (!TryLocate(elements, text, row, claimed, out var elementIndex))
                    {
                        skipped.Add($"{row.File}:{row.Line} {row.Property} - the element moved or changed");
                        continue;
                    }

                    var id = LocalizationTable.GetOrAddEntry(collection, row.Key);
                    LocalizationTable.SetValueIfEmpty(collection, id, "en", row.Text);

                    if (!byElement.TryGetValue(elementIndex, out var list))
                    {
                        list = new List<(Row, long)>();
                        byElement[elementIndex] = list;
                    }

                    list.Add((row, id));
                    claimed.Add((elementIndex, row.Property));
                    applied++;
                }

                if (byElement.Count == 0) continue;

                var newLine = NewLineOf(text);
                var edits = new List<Edit>(byElement.Count);

                foreach (var pair in byElement)
                {
                    var element = elements[pair.Key];
                    var indent = IndentOf(text, element.Index);
                    var lines = new StringBuilder();
                    foreach (var (row, id) in pair.Value)
                        lines.Append(BindingLine(row.Property, id, indent + "        ", newLine));

                    edits.Add(ExistingBindings(text, element, out var insertAt)
                        ? new Edit(insertAt, 0, lines.ToString())
                        : NewBlockEdit(text, element, indent, lines.ToString(), newLine));
                }

                // Bottom up: an edit shifts every offset after it, so applying the last one first
                // leaves the offsets still to be used exactly where they were measured.
                edits.Sort(static (a, b) => b.Index.CompareTo(a.Index));
                var builder = new StringBuilder(text);
                foreach (var edit in edits)
                {
                    if (edit.Length > 0) builder.Remove(edit.Index, edit.Length);
                    builder.Insert(edit.Index, edit.Replacement);
                }

                Write(group.Key, builder.ToString());
            }

            LocalizationTable.Save(collection);
            AssetDatabase.Refresh();

            var body = new StringBuilder();
            LocalizationReport.Section(body, "SKIPPED", skipped);
            LocalizationReport.Write("harvest-uxml-applied.txt",
                $"{applied} attributes bound, {skipped.Count} skipped.", body, skipped.Count > 0);
        }

        private static List<Row> Collect()
        {
            var rows = new List<Row>();
            var used = new HashSet<string>(LocalizationTable.Find() is { } collection
                ? LocalizationTable.Keys(collection)
                : new HashSet<string>());

            foreach (var file in Directory.GetFiles(UxmlRoot, "*.uxml", SearchOption.AllDirectories))
            {
                var shown = file.Replace(Path.DirectorySeparatorChar, '/');
                if (IsSkipped(shown)) continue;

                var text = File.ReadAllText(file);
                var scope = ScopeOf(shown);
                var domain = DomainOf(shown);

                foreach (Match element in ElementPattern.Matches(text))
                {
                    var tag = element.Groups["tag"].Value;
                    if (tag.StartsWith("/", StringComparison.Ordinal)) continue;
                    if (tag is "Bindings" or "UnityEngine.Localization.LocalizedString") continue;

                    var attrs = element.Groups["attrs"].Value;
                    if (attrs.Contains(RuntimeTextClass, StringComparison.Ordinal)) continue;

                    var name = NamePattern.Match(attrs).Groups["name"].Value;

                    foreach (var (attribute, property) in Attributes)
                    {
                        var value = AttributeValue(attrs, attribute);
                        if (!IsTranslatable(value)) continue;
                        if (IsAlreadyBound(text, element, property)) continue;

                        var key = Unique(used, Compose(scope, domain, LeafOf(name, attribute, value), attribute));
                        rows.Add(new Row(shown, LineOf(text, element.Index), tag, property, key, value));
                    }
                }
            }

            return rows;
        }

        // `<scope>_<domain>_<leaf>`, except where the file's own name IS the scope - EditorScreen in
        // the editor scope, GameScreen in the game one - and repeating it would spend a segment
        // saying nothing ("editor_editor_console-tab"). There the leaf is split instead: its last
        // hyphenated word becomes the leaf and the rest becomes the domain, which is what turns
        // "console-tab" into `editor_console_tab` and matches how the table already reads
        // (menu_quit-window_title, settings_graphics_render-scale).

        /// <summary> The proposed key for one attribute. </summary>
        private static string Compose(string scope, string domain, string leaf, string attribute)
        {
            if (domain != scope) return $"{scope}_{domain}_{leaf}";

            var split = leaf.LastIndexOf('-');
            return split > 0
                ? $"{scope}_{leaf[..split]}_{leaf[(split + 1)..]}"
                : $"{scope}_{leaf}_{attribute}";
        }

        // A key is proposed from the element's NAME when it has one, since that is what the author
        // already chose to call the thing, and from the text otherwise. Text is a worse source - it
        // changes, and two buttons reading "Add" collide - which is exactly what the report's key
        // column is for.
        private static string LeafOf(string name, string attribute, string value)
        {
            var leaf = !string.IsNullOrEmpty(name) ? name : Slug(value);
            if (leaf.Length == 0) leaf = attribute;

            // A tooltip and a label on the same element must not share one key: they are two
            // different texts about the same control.
            if (attribute is "tooltip" or "title") leaf = $"{leaf}-{attribute}";
            return Kebab(leaf);
        }

        private static string Unique(HashSet<string> used, string key)
        {
            if (used.Add(key)) return key;

            for (var i = 2; i < 100; i++)
            {
                var candidate = $"{key}-{i}";
                if (used.Add(candidate)) return candidate;
            }

            return key;
        }

        // `Assets/UI Toolkit/UXML/<Area>/<File>.uxml` -> the scope the key grammar already uses.
        // Utils and Values are the editor's own item templates and inspector value views; they carry
        // no area of their own and belong to the editor.
        private static string ScopeOf(string path)
        {
            if (path.Contains("/UXML/Menu/") || path.Contains("MenuRoot")) return "menu";
            if (path.Contains("/UXML/Game/") || path.Contains("GameRoot")) return "game";
            if (path.Contains("/UXML/Levels/")) return "level";
            if (path.Contains("SettingsScreen")) return "settings";
            if (path.Contains("/UXML/Root/")) return "root";
            return "editor";
        }

        private static string DomainOf(string path)
        {
            var name = Path.GetFileNameWithoutExtension(path);
            if (name.EndsWith("Screen", StringComparison.Ordinal)) name = name[..^"Screen".Length];
            return Kebab(name);
        }

        private static bool IsSkipped(string path)
        {
            foreach (var skipped in SkippedPaths)
                if (path.Contains(skipped, StringComparison.Ordinal))
                    return true;
            return false;
        }

        // Anything with no letter in it is a glyph rather than a word - "+", "×", "1", ">>" - and a
        // translator handed one of those has nothing to do with it.
        private static bool IsTranslatable(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;

            foreach (var symbol in value)
                if (char.IsLetter(symbol))
                    return true;
            return false;
        }

        // The binding sits inside the element, so "already bound" means a <Bindings> block naming
        // this property appears before the element's own closing tag. Scanning forward a bounded
        // distance is enough and cannot be confused by a sibling: a Bindings block is always the
        // element's FIRST child.
        private static bool IsAlreadyBound(string text, Match element, string attribute)
        {
            if (!FindDirectBindings(text, element, out var open, out var close)) return false;

            return text[open..close].Contains($"property=\"{attribute}\"", StringComparison.Ordinal);
        }

        // A <Bindings> block is a DIRECT CHILD of the element it binds, and it is not necessarily the
        // first one: UI Builder writes it wherever it likes, and SettingsScreen's own tabs carry
        // theirs AFTER a ScrollView holding thirty elements. Two cheaper rules were tried and both
        // were wrong - "within four characters of the tag" missed every one of them (these files
        // indent sixteen deep), and "the first <Bindings> ahead" then matched a CHILD's block and
        // called the parent bound. So the children are walked with a depth counter, and only depth
        // zero counts. That is what a Tab needs: its own label block sits past all its content.

        /// <summary> The element's own Bindings block, as offsets into <paramref name="text"/>:
        /// <paramref name="open"/> just after `&lt;Bindings&gt;`, <paramref name="close"/> at
        /// `&lt;/Bindings&gt;`. False when it has none. </summary>
        private static bool FindDirectBindings(string text, Match element, out int open, out int close)
        {
            open = -1;
            close = -1;

            // A self-closing element has no children at all, so it can carry no block.
            if (element.Groups["selfClose"].Value == "/") return false;

            var depth = 0;
            var i = element.Index + element.Length;

            while (i < text.Length)
            {
                var tag = text.IndexOf('<', i);
                if (tag < 0) return false;

                var end = text.IndexOf('>', tag);
                if (end < 0) return false;

                var inner = text[(tag + 1)..end];

                if (inner.StartsWith("!", StringComparison.Ordinal))
                {
                    i = end + 1;
                    continue;
                }

                if (inner.StartsWith("/", StringComparison.Ordinal))
                {
                    // The element's own closing tag: everything after it is somebody else's.
                    if (depth == 0) return false;
                    depth--;
                    i = end + 1;
                    continue;
                }

                var selfClosing = inner.EndsWith("/", StringComparison.Ordinal);

                if (depth == 0 && inner.StartsWith("Bindings", StringComparison.Ordinal) && !selfClosing)
                {
                    open = end + 1;
                    close = text.IndexOf("</Bindings>", open, StringComparison.Ordinal);
                    return close >= 0;
                }

                if (!selfClosing) depth++;
                i = end + 1;
            }

            return false;
        }

        private static string AttributeValue(string attrs, string attribute)
        {
            // (?<![\w-]) rather than \b: a word boundary sits between a hyphen and the word
            // after it, so `\btext` matches inside `placeholder-text` and reads a placeholder as the
            // element's own text. See the Attributes table above for what that cost.
            var match = Regex.Match(attrs, $@"(?<![\w-]){attribute}\s*=\s*""(?<value>[^""]*)""");
            return match.Success ? match.Groups["value"].Value : null;
        }

        // Finding the element again in Apply, by its own opening tag rather than by line number, and
        // returning WHICH element it is so several rows landing on one can be grouped.
        // The LINE decides which of several identical elements a row means, and it has to: the
        // editor screen carries FIVE identical `tooltip="Snapping"` buttons, one per timeline tab,
        // and matching by tag-and-text alone gave every one of those rows the same first button -
        // which took all five bindings while the other four stayed unbound. The line is only a
        // preference, not a requirement: a file edited between the report and the apply still binds,
        // it just falls back to the first unused candidate.
        private static bool TryLocate(List<Match> elements, string text, Row row,
            HashSet<(int Element, string Property)> used, out int index)
        {
            var fallback = -1;
            int.TryParse(row.Line, out var wanted);

            for (var i = 0; i < elements.Count; i++)
            {
                if (used.Contains((i, row.Property))) continue;

                var match = elements[i];
                if (match.Groups["tag"].Value != row.Tag) continue;

                var attrs = match.Groups["attrs"].Value;
                if (AttributeValue(attrs, row.Property) != row.Text) continue;
                if (IsAlreadyBound(text, match, row.Property)) continue;

                if (wanted > 0 && LineOf(text, match.Index) == row.Line)
                {
                    index = i;
                    return true;
                }

                if (fallback < 0) fallback = i;
            }

            index = fallback;
            return fallback >= 0;
        }

        // An element that ALREADY has a Bindings block (its text is bound, its tooltip is not) must
        // have the new lines put INSIDE that block. A second <Bindings> would be legal XML and wrong
        // markup - UI Toolkit reads one.
        private static bool ExistingBindings(string text, Match element, out int insertAt)
        {
            insertAt = -1;
            if (!FindDirectBindings(text, element, out _, out var close)) return false;

            // Before the closing tag's own line, so the inserted line keeps the block's indentation.
            insertAt = text.LastIndexOf('\n', close) + 1;
            return true;
        }

        private static Edit NewBlockEdit(string text, Match element, string indent, string lines, string newLine)
        {
            var inner = indent + "    ";
            var block = $"{newLine}{inner}<Bindings>{newLine}{lines}{inner}</Bindings>";

            // An ordinary element only gets the block inserted after its opening tag, and the block
            // must NOT end with a newline of its own: the file already carries one there, and adding
            // a second leaves a line of pure indentation behind every insertion.
            if (element.Groups["selfClose"].Value != "/")
                return new Edit(element.Index + element.Length, 0, block);

            // A self-closing element has to become a pair instead: its "/>" is REPLACED by ">", the
            // block, and a real closing tag on its own line. The replaced span starts at the slash
            // and walks back over any spaces before it, because UI Builder writes BOTH `.../>` and
            // `... />` - and taking the last two characters on faith leaves `... >` behind.
            var slash = element.Groups["selfClose"].Index;
            var start = slash;
            while (start > element.Index && text[start - 1] == ' ') start--;

            return new Edit(start, element.Index + element.Length - start,
                $">{block}{newLine}{indent}</{element.Groups["tag"].Value}>");
        }

        private static string BindingLine(string property, long id, string indent, string newLine)
            => $"{indent}<UnityEngine.Localization.LocalizedString property=\"{property}\" " +
               $"table=\"GUID:{TableGuid}\" entry=\"Id({id})\"/>{newLine}";

        // These files are LF in the repository while Environment.NewLine is CRLF here, so writing
        // the platform's separator would leave every touched file mixed - a diff of 800 insertions
        // is unreadable enough without that.
        private static string NewLineOf(string text)
            => text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

        // UI Toolkit writes these files with a BOM and Unity's own importer round-trips it, so
        // dropping it rewrites the first line of every file for no reason. The original's own BOM
        // decides, rather than a constant.
        // The BOM has to be read from the BYTES. File.ReadAllText decodes it away by design, so
        // asking the decoded string whether it starts with U+FEFF always answers no - which is how
        // the first full run silently stripped the mark from eight files that had one, rewriting
        // their first line for no reason.
        private static void Write(string path, string content)
        {
            var head = new byte[3];
            int read;
            using (var stream = File.OpenRead(path)) read = stream.Read(head, 0, 3);

            var hadBom = read == 3 && head[0] == 0xEF && head[1] == 0xBB && head[2] == 0xBF;
            File.WriteAllText(path, content, new UTF8Encoding(hadBom));
        }

        private static List<Row> ReadReport(string path, out List<string> rejected)
        {
            var rows = new List<Row>();
            rejected = new List<string>();

            foreach (var line in File.ReadAllLines(path))
            {
                if (line.Length == 0 || line[0] == '#') continue;

                var parts = line.Split('\t');
                if (parts.Length < 6) continue;

                var key = parts[4].Trim();
                if (!LocalizationKeyFormat.IsValid(key, out var reason))
                {
                    rejected.Add($"{parts[0]}:{parts[1]} - '{key}' {reason}");
                    continue;
                }

                rows.Add(new Row(parts[0], parts[1], parts[2], parts[3], key, Unescape(parts[5])));
            }

            return rows;
        }

        private static Dictionary<string, List<Row>> GroupByFile(List<Row> rows)
        {
            var grouped = new Dictionary<string, List<Row>>(StringComparer.Ordinal);
            foreach (var row in rows)
            {
                if (!grouped.TryGetValue(row.File, out var list))
                {
                    list = new List<Row>();
                    grouped[row.File] = list;
                }

                list.Add(row);
            }

            return grouped;
        }

        private static int CountDuplicateKeys(List<Row> rows)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var duplicates = 0;
            foreach (var row in rows)
                if (!seen.Add(row.Key))
                    duplicates++;
            return duplicates;
        }

        private static int CountFiles(List<Row> rows)
        {
            var files = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in rows) files.Add(row.File);
            return files.Count;
        }

        private static string IndentOf(string text, int index)
        {
            var lineStart = text.LastIndexOf('\n', Math.Max(0, index - 1)) + 1;
            var indent = new StringBuilder();
            for (var i = lineStart; i < index && (text[i] == ' ' || text[i] == '\t'); i++)
                indent.Append(text[i]);
            return indent.ToString();
        }

        private static string LineOf(string text, int index)
        {
            var line = 1;
            for (var i = 0; i < index; i++)
                if (text[i] == '\n')
                    line++;
            return line.ToString();
        }

        private static string Slug(string value)
        {
            var words = value.Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            var builder = new StringBuilder();
            for (var i = 0; i < words.Length && i < 3; i++)
            {
                if (builder.Length > 0) builder.Append('-');
                builder.Append(words[i]);
            }

            return builder.ToString();
        }

        private static string Kebab(string value)
        {
            var builder = new StringBuilder(value.Length + 4);
            var previousHyphen = true;

            foreach (var symbol in Boundaries(value))
            {
                if (symbol == '-')
                {
                    if (previousHyphen) continue;
                    previousHyphen = true;
                    builder.Append('-');
                    continue;
                }

                previousHyphen = false;
                builder.Append(symbol);
            }

            return builder.ToString().Trim('-');
        }

        // Word boundaries plus the character filter a key segment needs. A UXML element name or a
        // button's own text may carry spaces, dots, underscores, punctuation and non-Latin letters;
        // a key segment may carry a-z, 0-9 and the hyphen, so everything else becomes a boundary.
        // Duplicated rather than shared with EnumKeys because this assembly does not reference
        // Services.Shared - and the two rules are not the same one anyway: that one splits a CLR
        // identifier, this one flattens free text.
        private static string Boundaries(string value)
        {
            var builder = new StringBuilder(value.Length + 4);

            for (var i = 0; i < value.Length; i++)
            {
                var symbol = value[i];

                if (char.IsUpper(symbol) && i > 0 && !char.IsUpper(value[i - 1])) builder.Append('-');
                if (symbol is >= 'a' and <= 'z' or >= '0' and <= '9' or >= 'A' and <= 'Z')
                    builder.Append(char.ToLowerInvariant(symbol));
                else builder.Append('-');
            }

            return builder.ToString();
        }

        private static string Escape(string value)
            => value?.Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", string.Empty) ?? string.Empty;

        private static string Unescape(string value)
            => value?.Replace("\\t", "\t").Replace("\\n", "\n") ?? string.Empty;

        private readonly struct Row
        {
            public readonly string File;
            public readonly string Line;
            public readonly string Tag;
            public readonly string Property;
            public readonly string Key;
            public readonly string Text;

            public Row(string file, string line, string tag, string property, string key, string text)
            {
                File = file;
                Line = line;
                Tag = tag;
                Property = property;
                Key = key;
                Text = text;
            }
        }

        /// <summary> One rewrite of a file: replace <see cref="Length"/> characters at
        /// <see cref="Index"/> with <see cref="Replacement"/>. </summary>
        private readonly struct Edit
        {
            public readonly int Index;
            public readonly int Length;
            public readonly string Replacement;

            public Edit(int index, int length, string replacement)
            {
                Index = index;
                Length = length;
                Replacement = replacement;
            }
        }
    }
}