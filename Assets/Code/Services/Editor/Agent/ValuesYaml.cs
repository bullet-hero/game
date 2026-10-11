using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BH.Services.Editor.Agent
{
    // Not StringsYaml: that reader refuses dotted keys and bare numbers, which is all this file holds. A
    // value is kept exactly as written ("1.0" stays "1.0"), the way the site prints it on an English page.

    /// <summary> Reads <c>DocsPublic/values.yaml</c>: comments, blank lines and flat <c>key: value</c> lines
    /// whose value is a double-quoted string or a bare number. Any other line is refused with file and line.
    /// </summary>
    public static class ValuesYaml
    {
        /// <summary> The file, relative to the project root. </summary>
        public const string ProjectPath = "DocsPublic/values.yaml";

        /// <summary> Parses one file from disk. </summary>
        public static SortedDictionary<string, string> ReadFile(string path)
            => Read(File.ReadAllText(path, Encoding.UTF8), path);

        /// <summary> Parses the text; <paramref name="fileName"/> only names the file in an error. </summary>
        public static SortedDictionary<string, string> Read(string text, string fileName)
        {
            var values = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var lines = (text ?? string.Empty).TrimStart('﻿').Replace("\r\n", "\n").Split('\n');

            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].TrimEnd();
                if (line.Length == 0 || line[0] == '#') continue;

                var colon = line.IndexOf(": ", StringComparison.Ordinal);
                if (colon <= 0) throw Error(fileName, i, "expected 'key: value'");

                var key = line.Substring(0, colon);
                if (!IsKey(key)) throw Error(fileName, i, $"'{key}' is not a key (a-z, 0-9, '.', '-', '_')");

                var raw = line.Substring(colon + 2).Trim();
                var value = raw.Length >= 2 && raw[0] == '"' && raw[raw.Length - 1] == '"'
                    ? Unquote(raw, fileName, i)
                    : IsNumber(raw)
                        ? raw
                        : throw Error(fileName, i, $"'{raw}' is neither a quoted string nor a number");

                if (values.ContainsKey(key)) throw Error(fileName, i, $"'{key}' is defined twice");
                values[key] = value;
            }

            return values;
        }

        private static string Unquote(string raw, string fileName, int line)
        {
            var builder = new StringBuilder(raw.Length);
            for (var i = 1; i < raw.Length - 1; i++)
            {
                var c = raw[i];
                if (c == '"') throw Error(fileName, line, "an unescaped quote inside a string");

                if (c == '\\')
                {
                    if (i + 1 >= raw.Length - 1 || (raw[i + 1] != '"' && raw[i + 1] != '\\'))
                        throw Error(fileName, line, "only \\\" and \\\\ are escapes here");
                    c = raw[++i];
                }

                builder.Append(c);
            }

            return builder.ToString();
        }

        private static bool IsKey(string key)
        {
            foreach (var c in key)
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '.' || c == '-' || c == '_'))
                    return false;

            return key.Length > 0;
        }

        private static bool IsNumber(string raw)
        {
            var i = raw.StartsWith("-", StringComparison.Ordinal) ? 1 : 0;
            var digits = 0;
            var dot = false;
            for (; i < raw.Length; i++)
            {
                if (raw[i] >= '0' && raw[i] <= '9')
                {
                    digits++;
                    continue;
                }

                if (raw[i] != '.' || dot || digits == 0) return false;
                dot = true;
                digits = 0;
            }

            return digits > 0;
        }

        private static FormatException Error(string fileName, int line, string message)
            => new($"{fileName}:{line + 1}: {message}");
    }
}
