using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    // The migration away from `menu__quit-window__title` is the reason this type exists, so the
    // double-underscore case is the one test that must never be deleted: it is the exact shape the
    // whole string table was moved off, and nothing else in the project would notice it coming back.
    public class LocalizationKeyFormatTests
    {
        [TestCase("menu_quit-window_title")]
        [TestCase("root_common_game-name")]
        [TestCase("settings_graphics_postprocessing_render-white-balance")]
        [TestCase("hint_settings_graphics_audio_scrub")]
        [TestCase("editor_timeline-level_tools")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsValid_WithAKeyInTheProjectFormat_Accepts(string key)
        {
            Assert.IsTrue(LocalizationKeyFormat.IsValid(key, out var reason), reason);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsValid_WithDoubleUnderscores_Rejects()
        {
            Assert.IsFalse(LocalizationKeyFormat.IsValid("menu__quit-window__title", out _));
        }

        [TestCase("game-name")]
        [TestCase("settings_reset")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsValid_BelowTheSegmentMinimum_Rejects(string key)
        {
            Assert.IsFalse(LocalizationKeyFormat.IsValid(key, out _));
        }

        [TestCase("")]
        [TestCase(null)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsValid_WithNoKeyAtAll_Rejects(string key)
        {
            // The table shipped exactly one of these, and it is also the entry Csv.Export cannot
            // round trip - it writes a blank record for it, which re-imports as a junk new entry.
            Assert.IsFalse(LocalizationKeyFormat.IsValid(key, out _));
        }

        [TestCase("_menu_quit_title")]
        [TestCase("menu_quit_title_")]
        [TestCase("Menu_quit_title")]
        [TestCase("menu_quitWindow_title")]
        [TestCase("menu_-quit_title")]
        [TestCase("menu_quit-_title")]
        [TestCase("menu_quit window_title")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsValid_WithAMalformedSegment_Rejects(string key)
        {
            Assert.IsFalse(LocalizationKeyFormat.IsValid(key, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsValid_WhenRejecting_SaysWhy()
        {
            Assert.IsFalse(LocalizationKeyFormat.IsValid("Menu_quit_title", out var reason));
            Assert.IsNotEmpty(reason);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void HeaderAndBody_AppendTheirSuffixAndStayValid()
        {
            const string key = "hint_editor_timeline-level";

            Assert.AreEqual("hint_editor_timeline-level_header", LocalizationKeyFormat.Header(key));
            Assert.AreEqual("hint_editor_timeline-level_body", LocalizationKeyFormat.Body(key));

            Assert.IsTrue(LocalizationKeyFormat.IsValid(LocalizationKeyFormat.Header(key), out var headerReason),
                headerReason);
            Assert.IsTrue(LocalizationKeyFormat.IsValid(LocalizationKeyFormat.Body(key), out var bodyReason),
                bodyReason);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Summary_AppendsItsSuffixAndStaysValid()
        {
            const string key = "guide_start_what-is-level";

            Assert.AreEqual("guide_start_what-is-level_summary", LocalizationKeyFormat.Summary(key));
            Assert.IsTrue(LocalizationKeyFormat.IsValid(LocalizationKeyFormat.Summary(key), out var reason),
                reason);
        }

        // The three suffixes address three different entries of one article, so any two of them
        // colliding would make a guide row show its own body as a caption.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheThreeSuffixes_AreDistinct()
        {
            Assert.AreNotEqual(LocalizationKeyFormat.HeaderSuffix, LocalizationKeyFormat.BodySuffix);
            Assert.AreNotEqual(LocalizationKeyFormat.HeaderSuffix, LocalizationKeyFormat.SummarySuffix);
            Assert.AreNotEqual(LocalizationKeyFormat.BodySuffix, LocalizationKeyFormat.SummarySuffix);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryGetScope_ReturnsTheLeadingSegment()
        {
            Assert.IsTrue(LocalizationKeyFormat.TryGetScope("settings_graphics_framerate-target", out var scope));
            Assert.AreEqual("settings", scope);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryGetScope_WithAMalformedKey_Fails()
        {
            Assert.IsFalse(LocalizationKeyFormat.TryGetScope("menu__quit-window__title", out _));
        }
    }
}