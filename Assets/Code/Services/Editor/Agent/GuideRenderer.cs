using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BH.SDK.Agent;
using BH.Services.Editor.Localization;
using UnityEditor;
using UnityEngine;

namespace BH.Services.Editor.Agent
{
    // Renders, never copies: every topic is the public en pages with the site's own substitutions done here
    // ({{v:}} from values.yaml, {{ui:}} from game/en.yaml), so the AI reads what a reader of the site reads.
    // An unknown key fails the render as it fails the site build. LEVEL_MCP_PLAN_COMPLETED.md, "guide(topic)".

    /// <summary> Turns <see cref="AgentGuideManifest"/> topics into markdown files for <c>guide.get</c>:
    /// frontmatter stripped, placeholders substituted, wiki links reduced to plain titles. </summary>
    public sealed class GuideRenderer
    {
        /// <summary> The public docs, relative to the project root. </summary>
        public const string DocsRoot = "DocsPublic";

        /// <summary> The language the guide is rendered from. </summary>
        public const string Language = "en";

        private const string SiteBase = "https://bullethero.vertoker.net/";

        private static readonly Regex Placeholder = new(@"\\\{\{|\{\{(v|ui):([^}]*)\}\}", RegexOptions.Compiled);
        private static readonly Regex WikiLink = new(@"(!?)\[\[([^\]]+)\]\]", RegexOptions.Compiled);
        private static readonly Regex OrderPrefix = new(@"^[0-9]+_", RegexOptions.Compiled);

        private readonly IReadOnlyDictionary<string, string> _values;
        private readonly IReadOnlyDictionary<string, string> _ui;
        private readonly IReadOnlyDictionary<string, string> _titles;

        /// <param name="values"> <c>values.yaml</c>, key to value as written. </param>
        /// <param name="ui"> <c>game/en.yaml</c>, key to label. </param>
        /// <param name="titles"> A page's title by its path under <c>en/</c> without <c>.md</c>, and by its
        /// bare file name where that is unique. </param>
        public GuideRenderer(IReadOnlyDictionary<string, string> values, IReadOnlyDictionary<string, string> ui,
            IReadOnlyDictionary<string, string> titles)
        {
            _values = values;
            _ui = ui;
            _titles = titles;
        }

        /// <summary> One page as the guide shows it. Each unknown key adds an error naming the page and the
        /// key; the key is left in place. </summary>
        public string RenderPage(string page, string markdown, List<string> errors)
        {
            var text = StripFrontmatter((markdown ?? string.Empty).TrimStart('﻿').Replace("\r\n", "\n"));

            text = Placeholder.Replace(text, match =>
            {
                if (!match.Groups[1].Success) return "{{";

                var kind = match.Groups[1].Value;
                var key = match.Groups[2].Value;
                var table = kind == "v" ? _values : _ui;
                if (table.TryGetValue(key, out var value)) return value;

                errors.Add($"{page}: unknown {{{{{kind}:{key}}}}}");
                return match.Value;
            });

            return WikiLink.Replace(text, match => match.Groups[1].Length > 0
                ? $"(image: {match.Groups[2].Value})"
                : LinkText(match.Groups[2].Value));
        }

        /// <summary> A whole topic: a heading, then each page with its address on the site. A page
        /// <paramref name="readPage"/> cannot find is an error. </summary>
        public string RenderTopic(AgentGuideManifest.Topic topic, Func<string, string> readPage, List<string> errors,
            List<string> warnings)
        {
            if (topic.Name == AgentGuideManifest.Index) return IndexTopic();
            if (topic.Name == AgentGuideManifest.Context) return ContextTopic();

            var builder = new StringBuilder();
            builder.Append("# Guide: ").Append(topic.Name).Append("\n\n").Append(Capitalize(topic.Summary))
                .Append('\n');

            if (topic.Pages.Count == 0)
            {
                warnings.Add($"topic {topic.Name}: no public page yet, rendered as a stub");
                builder.Append("\nThis topic has no public page yet. Ask the author when in doubt.\n");
                return builder.ToString();
            }

            foreach (var entry in topic.Pages)
            {
                var mark = entry.IndexOf(AgentGuideManifest.SectionMark);
                var page = mark < 0 ? entry : entry.Substring(0, mark);

                var markdown = readPage(page);
                if (markdown == null)
                {
                    errors.Add($"topic {topic.Name}: {page} does not exist");
                    continue;
                }

                if (mark >= 0)
                {
                    var heading = entry.Substring(mark + 1);
                    markdown = Section(markdown, heading);
                    if (markdown == null)
                    {
                        errors.Add($"topic {topic.Name}: {page} has no section \"## {heading}\"");
                        continue;
                    }
                }

                builder.Append("\n---\n\nSource: ").Append(SiteAddress(page)).Append("\n\n");
                builder.Append(RenderPage(page, markdown, errors).Trim('\n')).Append('\n');
            }

            return builder.ToString();
        }

        /// <summary> One <c>##</c> section of a page, its heading included, up to the next <c>##</c>; null when
        /// the page has no such heading. </summary>
        public static string Section(string markdown, string heading)
        {
            var lines = (markdown ?? string.Empty).Replace("\r\n", "\n").Split('\n');
            var start = Array.IndexOf(lines, "## " + heading);
            if (start < 0) return null;

            var end = start + 1;
            while (end < lines.Length && !lines[end].StartsWith("## ", StringComparison.Ordinal)) end++;
            return string.Join("\n", lines, start, end - start);
        }

        /// <summary> The <c>index</c> topic: every topic with what it answers. </summary>
        public static string IndexTopic()
        {
            var builder = new StringBuilder("# Guide\n\nCall guide_get with one of these topics:\n\n");
            foreach (var topic in AgentGuideManifest.Topics)
                builder.Append("- ").Append(topic.Name).Append(" - ").Append(topic.Summary).Append('\n');

            return builder.ToString();
        }

        /// <summary> The <c>context</c> topic: what <c>ai/CONTEXT.md</c> is for and the skeleton it starts
        /// from. </summary>
        public static string ContextTopic()
        {
            var builder = new StringBuilder("# Guide: context\n\n");
            builder.Append("The level's ai/CONTEXT.md is what the next session reads first. Read it with ")
                .Append("context_read before working; record what a later session needs with context_write ")
                .Append(
                    "(heading with text appends under a heading). It is a file in the level folder, not an undo step.\n\n")
                .Append("Sections:\n\n");

            foreach (var section in AiContextDocument.Sections)
                builder.Append("- ").Append(section.Key).Append(" - ").Append(section.Value).Append('\n');

            builder.Append("\nA new file starts from this skeleton:\n\n```md\n").Append(AiContextDocument.Skeleton)
                .Append("```\n");
            return builder.ToString();
        }

        /// <summary> Renders every topic from <paramref name="projectRoot"/>'s public docs into
        /// <paramref name="outputDirectory"/>, replacing what is there. Nothing is written when a page
        /// fails; the exception lists every failure. Returns the warnings. </summary>
        public static List<string> RenderAll(string projectRoot, string outputDirectory)
        {
            var docs = Path.Combine(projectRoot, DocsRoot);
            var language = Path.Combine(docs, Language);
            var renderer = new GuideRenderer(
                ValuesYaml.ReadFile(Path.Combine(projectRoot, ValuesYaml.ProjectPath)),
                StringsSync.ReadFile(Path.Combine(projectRoot, StringsSync.PathOf(Language))),
                ReadTitles(language));

            var errors = new List<string>();
            var warnings = new List<string>();
            var rendered = new Dictionary<string, string>();
            foreach (var topic in AgentGuideManifest.Topics)
                rendered[topic.Name] = renderer.RenderTopic(topic, page => ReadPage(language, page), errors, warnings);

            if (errors.Count > 0)
                throw new InvalidOperationException(
                    $"The MCP guide was not rendered ({errors.Count} problems):\n" + string.Join("\n", errors));

            Directory.CreateDirectory(outputDirectory);
            foreach (var stale in Directory.GetFiles(outputDirectory, "*" + AgentGuideManifest.Extension))
                if (!rendered.ContainsKey(Path.GetFileNameWithoutExtension(stale)))
                    File.Delete(stale);

            var utf8 = new UTF8Encoding(false);
            foreach (var pair in rendered)
                File.WriteAllText(Path.Combine(outputDirectory, pair.Key + AgentGuideManifest.Extension), pair.Value,
                    utf8);

            return warnings;
        }

        /// <summary> Every page's title under a language folder, keyed as the constructor says. </summary>
        public static Dictionary<string, string> ReadTitles(string languageFolder)
        {
            var titles = new Dictionary<string, string>(StringComparer.Ordinal);
            var byName = new Dictionary<string, string>(StringComparer.Ordinal);
            var repeated = new HashSet<string>(StringComparer.Ordinal);

            foreach (var file in Directory.GetFiles(languageFolder, "*.md", SearchOption.AllDirectories))
            {
                var title = ReadTitle(File.ReadAllText(file, Encoding.UTF8));
                if (title == null) continue;

                var relative = file.Substring(languageFolder.Length + 1).Replace('\\', '/');
                titles[relative.Substring(0, relative.Length - 3)] = title;

                var name = Path.GetFileNameWithoutExtension(file);
                if (!byName.TryAdd(name, title)) repeated.Add(name);
            }

            foreach (var pair in byName)
                if (!repeated.Contains(pair.Key))
                    titles.TryAdd(pair.Key, pair.Value);

            return titles;
        }

        /// <summary> A page's address on the site: no language, order prefix or <c>index</c>. </summary>
        public static string SiteAddress(string page)
        {
            var parts = new List<string>();
            foreach (var part in page.Substring(0, page.Length - AgentGuideManifest.Extension.Length).Split('/'))
            {
                var name = OrderPrefix.Replace(part, string.Empty);
                if (name != "index") parts.Add(name);
            }

            return SiteBase + string.Join("/", parts);
        }

        [MenuItem("Tools/MCP/Render Guide")]
        private static void RenderFromMenu()
        {
            var output = Path.Combine(Application.streamingAssetsPath, AgentGuideManifest.Folder);
            try
            {
                var warnings = RenderAll(ProjectRoot(), output);
                AssetDatabase.Refresh();
                Debug.Log($"[MCP] Guide rendered: {AgentGuideManifest.Topics.Count} topics into {output}." +
                          (warnings.Count == 0 ? string.Empty : "\n" + string.Join("\n", warnings)));
            }
            catch (Exception exception)
            {
                Debug.LogError(exception.Message);
            }
        }

        /// <summary> The project root: the folder holding <c>Assets</c>. </summary>
        public static string ProjectRoot() => Directory.GetParent(Application.dataPath).FullName;

        private string LinkText(string target)
        {
            var bar = target.IndexOf('|');
            if (bar >= 0) return target.Substring(bar + 1);

            var hash = target.IndexOf('#');
            var page = hash >= 0 ? target.Substring(0, hash) : target;
            var anchor = hash >= 0 ? target.Substring(hash + 1) : null;
            if (page.Length == 0) return anchor ?? string.Empty;

            var title = _titles.TryGetValue(page, out var known) ? known
                : _titles.TryGetValue("docs/" + page, out known) ? known
                : OrderPrefix.Replace(page.Substring(page.LastIndexOf('/') + 1), string.Empty).Replace('-', ' ');

            return anchor == null ? title : $"{title} ({anchor})";
        }

        private static string ReadPage(string languageFolder, string page)
        {
            var path = Path.Combine(languageFolder, page);
            return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
        }

        private static string StripFrontmatter(string text)
        {
            if (!text.StartsWith("---\n", StringComparison.Ordinal)) return text;

            var end = text.IndexOf("\n---\n", 3, StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(end + 5).TrimStart('\n');
        }

        private static string ReadTitle(string markdown)
        {
            var text = markdown.TrimStart('﻿').Replace("\r\n", "\n");
            if (!text.StartsWith("---\n", StringComparison.Ordinal)) return null;

            var end = text.IndexOf("\n---\n", 3, StringComparison.Ordinal);
            if (end < 0) return null;

            foreach (var line in text.Substring(4, end - 4).Split('\n'))
            {
                if (!line.StartsWith("title:", StringComparison.Ordinal)) continue;

                var title = line.Substring(6).Trim();
                return title.Length >= 2 && title[0] == '"' && title[title.Length - 1] == '"'
                    ? title.Substring(1, title.Length - 2)
                    : title;
            }

            return null;
        }

        private static string Capitalize(string text)
            => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}