using System;
using System.Collections.Generic;
using System.IO;
using BH.SDK.Agent;
using BH.Services.Editor.Agent;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    public class GuideRendererTests
    {
        private static GuideRenderer Renderer() => new(
            new Dictionary<string, string> { ["avatar.move-speed"] = "15", ["version.gv"] = "1.2.0" },
            new Dictionary<string, string> { ["menu_main_levels-btn"] = "Levels" },
            new Dictionary<string, string>
                { ["6_avatar"] = "Avatar and movement", ["docs/2_editor/index"] = "Level editor" });

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RenderPage_StripsFrontmatter_AndSubstitutesBothKinds()
        {
            var errors = new List<string>();
            const string page = "---\r\ntitle: X\r\ndate: 2026-10-11\r\ntags: [player]\r\n---\r\n\r\n# X\r\n\r\n" +
                                "Walks {{v:avatar.move-speed}} units, press `{{ui:menu_main_levels-btn}}`, write \\{{v:x}}.\r\n";

            var text = Renderer().RenderPage("docs/x.md", page, errors);

            CollectionAssert.IsEmpty(errors);
            Assert.AreEqual("# X\n\nWalks 15 units, press `Levels`, write {{v:x}}.\n", text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RenderPage_AnUnknownKey_IsAnErrorNamingThePageAndTheKey()
        {
            var errors = new List<string>();

            Renderer().RenderPage("docs/x.md", "{{v:no.such}} and {{ui:nope_nope_nope}}", errors);

            CollectionAssert.AreEqual(
                new[] { "docs/x.md: unknown {{v:no.such}}", "docs/x.md: unknown {{ui:nope_nope_nope}}" },
                errors);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RenderPage_TurnsWikiLinksIntoPlainTitles()
        {
            var errors = new List<string>();

            var text = Renderer().RenderPage("docs/x.md",
                "[[6_avatar]], [[6_avatar#Dash]], [[13_sandbox|the tutorial]], [[2_editor/index]], " +
                "[[3_difficulty-curve]], [[#Logs]], ![[file.png]]", errors);

            Assert.AreEqual("Avatar and movement, Avatar and movement (Dash), the tutorial, Level editor, " +
                            "difficulty curve, Logs, (image: file.png)", text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheGeneratedTopics_ListEveryTopic_AndCarryTheSkeleton()
        {
            var index = GuideRenderer.IndexTopic();
            foreach (var topic in AgentGuideManifest.Topics) StringAssert.Contains("- " + topic.Name + " - ", index);

            StringAssert.Contains(AiContextDocument.Skeleton, GuideRenderer.ContextTopic());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RenderTopic_AMissingPage_IsAnError_AndATopicWithNoPages_AWarning()
        {
            var errors = new List<string>();
            var warnings = new List<string>();
            var renderer = Renderer();

            AgentGuideManifest.TryGet("time", out var time);
            renderer.RenderTopic(time, _ => null, errors, warnings);
            var pageless = new AgentGuideManifest.Topic("pageless", "a topic with no page yet");
            var stub = renderer.RenderTopic(pageless, _ => null, errors, warnings);

            Assert.AreEqual(time.Pages.Count, errors.Count);
            StringAssert.StartsWith("topic time: ", errors[0]);
            Assert.AreEqual(1, warnings.Count);
            StringAssert.StartsWith("# Guide: pageless", stub);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SiteAddress_DropsOrderPrefixesAndIndex()
        {
            Assert.AreEqual("https://bullethero.vertoker.net/docs/editor/basics/frames-and-time",
                GuideRenderer.SiteAddress("docs/2_editor/1_basics/4_frames-and-time.md"));
            Assert.AreEqual("https://bullethero.vertoker.net/docs/editor",
                GuideRenderer.SiteAddress("docs/2_editor/index.md"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void RenderAll_OverTheRealDocs_WritesEveryTopic_WithNoPlaceholderLeft()
        {
            Assert.IsTrue(Directory.Exists(GuideRenderer.DocsRoot), "DocsPublic submodule is not checked out.");
            var output = Path.Combine(Path.GetTempPath(), "bh-guide-" + Guid.NewGuid().ToString("N"));
            try
            {
                File.WriteAllText(Path.Combine(Directory.CreateDirectory(output).FullName, "stale.md"), "old");

                GuideRenderer.RenderAll(Directory.GetCurrentDirectory(), output);

                Assert.IsFalse(File.Exists(Path.Combine(output, "stale.md")));
                foreach (var topic in AgentGuideManifest.Topics)
                {
                    var text = File.ReadAllText(Path.Combine(output, topic.Name + AgentGuideManifest.Extension));
                    StringAssert.DoesNotContain("{{v:", text, topic.Name);
                    StringAssert.DoesNotContain("{{ui:", text, topic.Name);
                    StringAssert.DoesNotContain("[[", text, topic.Name);
                    StringAssert.DoesNotStartWith("---", text, topic.Name);
                }
            }
            finally
            {
                if (Directory.Exists(output)) Directory.Delete(output, true);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Section_CutsOneHeadingUpToTheNext_OrIsNull()
        {
            const string page = "# Page\n\n## One\na\n### Deeper\nb\n## Two\nc";

            Assert.AreEqual("## One\na\n### Deeper\nb", GuideRenderer.Section(page, "One"));
            Assert.AreEqual("## Two\nc", GuideRenderer.Section(page, "Two"));
            Assert.IsNull(GuideRenderer.Section(page, "Three"));
        }
    }
}