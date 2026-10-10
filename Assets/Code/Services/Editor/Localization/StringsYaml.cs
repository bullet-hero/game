using System;
using System.Collections.Generic;
using System.Text;
using BH.Shared.Utils;

namespace BH.Services.Editor.Localization
{
    // NOT a YAML parser and must not grow into one: it reads exactly the three line shapes the writer
    // produces (`# comment`, `key: "escaped"`, `key: |-` block), so export then import changes nothing.
    // Anything else is a FormatException naming file and line. A leading BOM and trailing '\r' are skipped.

    /// <summary> Reader and writer for the flat key/value subset of YAML the string files use. </summary>
    public static class StringsYaml
    {
        private const string BlockMarker = "|-";
        private const string Indent = "  ";

        /// <summary> The file text for <paramref name="entries"/>: a comment line, then one entry per
        /// key in ordinal order. UTF-8 without BOM and '\n' line endings are the caller's to keep. </summary>
        public static string Write(IEnumerable<KeyValuePair<string, string>> entries, string comment)
        {
            var sorted = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in entries)
            {
                if (!LocalizationKeyFormat.IsValid(pair.Key, out var reason))
                    throw new ArgumentException($"Key '{pair.Key}' breaks the grammar: {reason}");
                sorted.Add(pair.Key, pair.Value ?? string.Empty);
            }

            var text = new StringBuilder();
            text.Append("# ").Append(comment).Append('\n');

            foreach (var pair in sorted)
            {
                text.Append(pair.Key).Append(": ");
                if (FitsBlock(pair.Value)) AppendBlock(text, pair.Value);
                else AppendQuoted(text, pair.Value);
                text.Append('\n');
            }

            return text.ToString();
        }

        /// <summary> Parses a file the writer produced. <paramref name="fileName"/> is only for the
        /// error message. Throws <see cref="FormatException"/> on any line outside the subset. </summary>
        public static SortedDictionary<string, string> Read(string text, string fileName)
        {
            var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
            if (text.Length > 0 && text[0] == '﻿') text = text.Substring(1);

            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++) lines[i] = lines[i].TrimEnd('\r');

            var index = 0;
            while (index < lines.Length)
            {
                var line = lines[index];
                var lineNumber = index + 1;
                index++;

                if (line.Length == 0 || line[0] == '#') continue;

                var colon = line.IndexOf(": ", StringComparison.Ordinal);
                if (colon <= 0) throw Error(fileName, lineNumber, "expected 'key: value'");

                var key = line.Substring(0, colon);
                if (!LocalizationKeyFormat.IsValid(key, out var reason))
                    throw Error(fileName, lineNumber, $"key '{key}' breaks the grammar: {reason}");
                if (result.ContainsKey(key))
                    throw Error(fileName, lineNumber, $"duplicate key '{key}'");

                var rest = line.Substring(colon + 2);
                string value;
                if (rest == BlockMarker) value = ReadBlock(lines, ref index, fileName, lineNumber);
                else if (rest.Length >= 2 && rest[0] == '"') value = ParseQuoted(rest, fileName, lineNumber);
                else throw Error(fileName, lineNumber, "a value is either \"quoted\" or a |- block");

                result.Add(key, value);
            }

            return result;
        }

        // The block form is used only where YAML reads it back identically: '|-' strips the final newline,
        // takes its indentation from the first line, and editors strip whitespace-only/trailing-space lines.
        private static bool FitsBlock(string value)
        {
            if (value.IndexOf('\n') < 0) return false;
            if (value.IndexOf('\r') >= 0 || value.IndexOf('\t') >= 0) return false;
            if (value[0] == ' ' || value[value.Length - 1] == '\n') return false;

            foreach (var line in value.Split('\n'))
                if (line.Length > 0 && line[line.Length - 1] == ' ')
                    return false;
            return true;
        }

        private static void AppendBlock(StringBuilder text, string value)
        {
            text.Append(BlockMarker);
            foreach (var line in value.Split('\n'))
            {
                text.Append('\n');
                if (line.Length > 0) text.Append(Indent).Append(line);
            }
        }

        private static void AppendQuoted(StringBuilder text, string value)
        {
            text.Append('"');
            foreach (var c in value)
            {
                switch (c)
                {
                    case '\\': text.Append("\\\\"); break;
                    case '"': text.Append("\\\""); break;
                    case '\n': text.Append("\\n"); break;
                    case '\t': text.Append("\\t"); break;
                    case '\r': text.Append("\\r"); break;
                    default: text.Append(c); break;
                }
            }

            text.Append('"');
        }

        /// <summary> Consumes the block's lines, leaving <paramref name="index"/> on the first line
        /// after it. Trailing blank lines are the gap before the next entry, never content. </summary>
        private static string ReadBlock(string[] lines, ref int index, string fileName, int keyLine)
        {
            var body = new List<string>();
            while (index < lines.Length)
            {
                var line = lines[index];
                if (line.Length == 0) body.Add(string.Empty);
                else if (line.StartsWith(Indent, StringComparison.Ordinal)) body.Add(line.Substring(Indent.Length));
                else break;
                index++;
            }

            while (body.Count > 0 && body[body.Count - 1].Length == 0) body.RemoveAt(body.Count - 1);
            if (body.Count == 0)
                throw index < lines.Length && lines[index].Length > 0
                    ? Error(fileName, index + 1, "a |- block line must be indented two spaces")
                    : Error(fileName, keyLine, "a |- block with no lines");
            return string.Join("\n", body);
        }

        private static string ParseQuoted(string rest, string fileName, int lineNumber)
        {
            var value = new StringBuilder(rest.Length);
            for (var i = 1; i < rest.Length; i++)
            {
                var c = rest[i];
                if (c == '"')
                {
                    if (i != rest.Length - 1) throw Error(fileName, lineNumber, "text after the closing quote");
                    return value.ToString();
                }

                if (c != '\\')
                {
                    value.Append(c);
                    continue;
                }

                if (++i >= rest.Length) break;
                switch (rest[i])
                {
                    case '\\': value.Append('\\'); break;
                    case '"': value.Append('"'); break;
                    case 'n': value.Append('\n'); break;
                    case 't': value.Append('\t'); break;
                    case 'r': value.Append('\r'); break;
                    default: throw Error(fileName, lineNumber, $"unknown escape '\\{rest[i]}'");
                }
            }

            throw Error(fileName, lineNumber, "no closing quote");
        }

        private static FormatException Error(string fileName, int lineNumber, string message) =>
            new($"{fileName}:{lineNumber}: {message}");
    }
}