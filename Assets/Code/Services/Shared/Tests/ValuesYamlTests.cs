using System;
using System.IO;
using BH.Services.Editor.Agent;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    public class ValuesYamlTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Read_KeepsEveryValueExactlyAsWritten()
        {
            const string text = "﻿# Versions\r\nversion.gv: \"1.2.0\"\r\n\r\navatar.damage-timeout: 1.0\n" +
                                "camera.default-height: 10\nneg: -0.5\nquoted: \"say \\\"hi\\\" \\\\ there\"\n";

            var values = ValuesYaml.Read(text, "values.yaml");

            Assert.AreEqual(5, values.Count);
            Assert.AreEqual("1.2.0", values["version.gv"]);
            Assert.AreEqual("1.0", values["avatar.damage-timeout"]);
            Assert.AreEqual("10", values["camera.default-height"]);
            Assert.AreEqual("-0.5", values["neg"]);
            Assert.AreEqual("say \"hi\" \\ there", values["quoted"]);
        }

        [TestCase("key value")]
        [TestCase("Key: 1")]
        [TestCase("key: one")]
        [TestCase("key: 1.")]
        [TestCase("key: 1 # note")]
        [TestCase("key: \"a\"b\"")]
        [TestCase("key: \"a\\nb\"")]
        [TestCase("key: 1\nkey: 2")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Read_RefusesAnyOtherLine_NamingFileAndLine(string text)
        {
            var exception = Assert.Throws<FormatException>(() => ValuesYaml.Read("# head\n" + text, "values.yaml"));

            StringAssert.StartsWith("values.yaml:", exception.Message);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void TheRealFile_Reads_AndHoldsTheVersions()
        {
            Assert.IsTrue(File.Exists(ValuesYaml.ProjectPath), "DocsPublic submodule is not checked out.");

            var values = ValuesYaml.ReadFile(ValuesYaml.ProjectPath);

            Assert.IsTrue(values.ContainsKey("version.gv"));
            Assert.IsTrue(values.ContainsKey("camera.default-height"));
        }
    }
}
