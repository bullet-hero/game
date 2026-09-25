using System;
using System.Collections.Generic;
using BH.Services.Editor.Localization;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    [TestFixture]
    public class StringsYamlTests
    {
        private const string Key = "editor_common_apply";

        private static IEnumerable<string> RoundTripValues()
        {
            yield return "";
            yield return "Apply";
            yield return "say \"hi\" \\ back\\slash";
            yield return "a\nb";
            yield return "a\n\nb";
            yield return "ends in newline\n";
            yield return "trailing space \nnext";
            yield return " leading space\nnext";
            yield return "windows\r\nline";
            yield return "tab\there";
            yield return "Кириллица: «ёлка»";
            yield return "{0} of {count:plural:one|many}";
            yield return "<link=\"https://x\">x</link> # not: a comment";
            yield return "<b>Header.</b>\n\n  indented later line\nlast";
        }

        [TestCaseSource(nameof(RoundTripValues))]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WriteThenRead_ReturnsTheSameValue(string value)
        {
            var text = StringsYaml.Write(new Dictionary<string, string> { [Key] = value }, "test");
            var read = StringsYaml.Read(text, "test.yaml");

            Assert.AreEqual(1, read.Count, text);
            Assert.AreEqual(value, read[Key], text);
            Assert.AreEqual(text, StringsYaml.Write(read, "test"), "a second write moved bytes");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Write_UsesABlockOnlyForCleanMultiLineText()
        {
            var text = StringsYaml.Write(new Dictionary<string, string>
            {
                ["menu_a_block"] = "one\n\ntwo",
                ["menu_b_quoted"] = "one\n",
                ["menu_c_single"] = "one",
            }, "test");

            Assert.AreEqual(
                "# test\n" +
                "menu_a_block: |-\n  one\n\n  two\n" +
                "menu_b_quoted: \"one\\n\"\n" +
                "menu_c_single: \"one\"\n",
                text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Write_SortsKeysOrdinally()
        {
            var text = StringsYaml.Write(new Dictionary<string, string>
            {
                ["menu_b_x"] = "2",
                ["menu_a-z_x"] = "1",
                ["menu_a_x"] = "3",
            }, "test");

            Assert.AreEqual("# test\nmenu_a-z_x: \"1\"\nmenu_a_x: \"3\"\nmenu_b_x: \"2\"\n", text);
        }

        [TestCase("menu_a_x: |-\n\tone\n", 2, TestName = "Read_RejectsATabIndentedLine")]
        [TestCase("# c\nmenu_a_x \"one\"\n", 2, TestName = "Read_RejectsAMissingColon")]
        [TestCase("menu_a_x: \"one\"\nmenu_a_x: \"two\"\n", 2, TestName = "Read_RejectsADuplicateKey")]
        [TestCase("menu_a_x: one\n", 1, TestName = "Read_RejectsABareValue")]
        [TestCase("menu_a_x: \"one\" tail\n", 1, TestName = "Read_RejectsTextAfterTheQuote")]
        [TestCase("menu_a_x: \"a\\qb\"\n", 1, TestName = "Read_RejectsAnUnknownEscape")]
        [TestCase("Menu__A: \"one\"\n", 1, TestName = "Read_RejectsAKeyOutsideTheGrammar")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Read_RejectsLinesOutsideTheSubset(string text, int line)
        {
            var e = Assert.Throws<FormatException>(() => StringsYaml.Read(text, "bad.yaml"));
            StringAssert.StartsWith($"bad.yaml:{line}:", e.Message);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Read_ToleratesABomAndCrlf()
        {
            var read = StringsYaml.Read("﻿# c\r\nmenu_a_x: |-\r\n  one\r\n\r\n  two\r\nmenu_b_x: \"3\"\r\n", "crlf.yaml");

            Assert.AreEqual("one\n\ntwo", read["menu_a_x"]);
            Assert.AreEqual("3", read["menu_b_x"]);
        }
    }
}
