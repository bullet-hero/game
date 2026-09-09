using BH.Shared.Logging;
using NUnit.Framework;
using UnityEngine;

namespace BH.Shared.Tests
{
    // EVERY LOG LINE IN THE PROJECT GOES THROUGH THIS, and it is markup being built by string
    // concatenation - so the failure is not an exception, it is a console full of visible
    // `<color=#...>` tags, or a line where the tag opened and never closed and every subsequent line
    // came out tinted. Both are the kind of thing a developer works around rather than reports.
    //
    // The colour itself is DETERMINISTIC per type name, and that is the property worth pinning: the
    // whole point of colouring a log prefix is that the same subsystem is the same colour across a
    // session and across runs, so a reader learns the palette. A cache keyed on a hash also has the
    // failure mode a cache keyed on a hash always has - two names colliding - and the test that
    // catches it is one that asks for many names rather than two.
    //
    // The light floor is what keeps it legible: the console is dark, and a channel of 0 would put a
    // type's name into the background. It is applied to RGB and never to alpha.

    /// <summary> ColorNameCache's determinism and light floor, and RichTextColorize's tag balance. </summary>
    public class LoggingColorTests
    {
        private const byte MinLightColor = 128;

        [SetUp]
        public void SetUp() => ColorNameCache.ClearCache();

        #region ColorNameCache

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetRandomColor_IsTheSameEveryTimeForOneName()
        {
            var first = ColorNameCache.GetRandomColor("LevelPlayer");
            var second = ColorNameCache.GetRandomColor("LevelPlayer");

            Assert.AreEqual(first, second);

            // And across a cache clear, or the palette would change mid-session.
            ColorNameCache.ClearCache();
            Assert.AreEqual(first, ColorNameCache.GetRandomColor("LevelPlayer"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetRandomColor_StaysAboveTheLightFloorSoItReadsOnADarkConsole()
        {
            foreach (var name in new[] { "A", "LevelPlayer", "RegistryManager", "", "x" })
            {
                var color = ColorNameCache.GetRandomColor(name);

                Assert.GreaterOrEqual(color.r, MinLightColor, $"'{name}' red");
                Assert.GreaterOrEqual(color.g, MinLightColor, $"'{name}' green");
                Assert.GreaterOrEqual(color.b, MinLightColor, $"'{name}' blue");
                Assert.AreEqual(byte.MaxValue, color.a, $"'{name}' must be fully opaque");
            }
        }

        // Different subsystems have to be TELLABLE APART, which is the whole reason the prefix is
        // coloured. A handful of names all landing on one colour is a cache doing nothing useful.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetRandomColor_SpreadsRealTypeNamesAcrossThePalette()
        {
            var names = new[]
            {
                "LevelPlayer", "RegistryManager", "FileLoaderService", "ScopeManager",
                "KeybindingsService", "StatisticsStore", "PrefabMaterializer", "ControlService",
            };

            var distinct = new System.Collections.Generic.HashSet<Color32>();
            foreach (var name in names) distinct.Add(ColorNameCache.GetRandomColor(name));

            Assert.GreaterOrEqual(distinct.Count, names.Length - 1,
                "the log prefix colours collapsed onto each other, which is what they exist to avoid");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetRandomHexColor_IsSixUppercaseHexDigitsBehindAHash()
        {
            var hex = ColorNameCache.GetRandomHexColor("LevelPlayer");

            Assert.AreEqual(7, hex.Length, hex);
            Assert.AreEqual('#', hex[0]);

            for (var i = 1; i < hex.Length; i++)
            {
                var digit = hex[i];
                Assert.IsTrue(digit is >= '0' and <= '9' or >= 'A' and <= 'F',
                    $"'{hex}' holds '{digit}', which is not an uppercase hex digit");
            }
        }

        // The hex has to describe the colour the other overload hands back, or a log line and
        // anything drawing the same name disagree.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetRandomHexColor_DescribesTheSameColourAsGetRandomColor()
        {
            const string name = "RegistryManager";
            var color = ColorNameCache.GetRandomColor(name);
            var hex = ColorNameCache.GetRandomHexColor(name);

            Assert.AreEqual($"#{color.r:X2}{color.g:X2}{color.b:X2}", hex);
        }

        #endregion

        #region RichTextColorize

        // The operator is the whole surface of the colouring half, and an unbalanced tag tints every
        // line after it rather than only its own.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheColorOperator_WrapsTheTextInABalancedTag()
        {
            var result = "hello" % RichTextColorize.Red;

            Assert.IsTrue(result.StartsWith("<color=#"), result);
            Assert.IsTrue(result.EndsWith("</color>"), result);
            Assert.IsTrue(result.Contains("hello"), result);
            Assert.AreEqual(1, CountOf(result, "<color="), "more than one tag opened");
            Assert.AreEqual(1, CountOf(result, "</color>"), "the tag count is unbalanced");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AutoColorize_MarksBracketsAndAsterisksAndBalancesEveryTag()
        {
            var result = RichTextColorize.AutoColorize("saved [level.json] in *120 ms*");

            Assert.AreEqual(2, CountOf(result, "<color="), result);
            Assert.AreEqual(2, CountOf(result, "</color>"), result);
            Assert.IsTrue(result.Contains("level.json"), result);
            Assert.IsTrue(result.Contains("120 ms"), result);
        }

        // Keeping the markers is the default because the plain text is what a log FILE holds - the
        // brackets are part of the message, not decoration the colour replaces.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AutoColorize_KeepsTheMarkersByDefaultAndDropsThemWhenAsked()
        {
            Assert.IsTrue(RichTextColorize.AutoColorize("[a]").Contains("[a]"));
            Assert.IsFalse(RichTextColorize.AutoColorize("[a]", keepMarkers: false).Contains("[a]"));

            Assert.IsTrue(RichTextColorize.AutoColorize("*a*").Contains("*a*"));
            Assert.IsFalse(RichTextColorize.AutoColorize("*a*", keepMarkers: false).Contains("*a*"));
        }

        // A message with nothing to mark must come back byte-identical: every log line goes through
        // this, and a stray tag on an ordinary line is the commonest way rich text leaks into a file.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AutoColorize_LeavesAPlainMessageAlone()
        {
            const string plain = "level loaded";

            Assert.AreEqual(plain, RichTextColorize.AutoColorize(plain));
            Assert.AreEqual(string.Empty, RichTextColorize.AutoColorize(string.Empty));
            Assert.IsNull(RichTextColorize.AutoColorize(null));
        }

        // A double asterisk is not an emphasis marker - the pattern excludes it on purpose, since a
        // log line quoting `**` is ordinary text.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AutoColorize_IgnoresDoubleAsterisks()
        {
            const string text = "a **b** c";

            Assert.AreEqual(text, RichTextColorize.AutoColorize(text));
        }

        // An unclosed marker is what a truncated message looks like, and it must not open a tag that
        // never closes.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AutoColorize_LeavesAnUnclosedMarkerAlone()
        {
            foreach (var text in new[] { "a [b", "a *b", "]a[" })
            {
                var result = RichTextColorize.AutoColorize(text);
                Assert.AreEqual(CountOf(result, "<color="), CountOf(result, "</color>"),
                    $"'{text}' produced an unbalanced tag: '{result}'");
            }
        }

        private static int CountOf(string text, string needle)
        {
            var count = 0;
            for (var i = text.IndexOf(needle, System.StringComparison.Ordinal);
                 i >= 0;
                 i = text.IndexOf(needle, i + needle.Length, System.StringComparison.Ordinal))
                count++;
            return count;
        }

        #endregion
    }
}
