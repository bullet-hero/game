using System.IO;
using System.Runtime.InteropServices;
using BH.SDK.Agent;
using BH.Services.Editor.Build;
using BH.Services.Shared.Agent;
using NUnit.Framework;
using UnityEditor;

namespace BH.Services.Shared.Tests
{
    /// <summary> AgentServerLayout: which server binaries a build carries, and that each lands exactly
    /// where the built player looks for it (AgentServerFiles.InstalledBinary, Copy client config). </summary>
    public class AgentServerLayoutTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Windows_OneBinaryBesideTheExecutable()
        {
            var outputs = AgentServerLayout.Resolve(BuildTarget.StandaloneWindows64,
                Path.Combine("builds", "win", "Bullet Hero.exe"));

            Assert.AreEqual(1, outputs.Count);
            Assert.AreEqual("win-x64", outputs[0].RuntimeId);
            Assert.AreEqual(Path.GetFullPath(Path.Combine("builds", "win")), outputs[0].Directory);
            Assert.AreEqual(Path.GetFullPath(Path.Combine("builds", "win", "Bullet Hero MCP.exe")),
                outputs[0].BinaryPath);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Linux_OneBinaryBesideTheExecutable()
        {
            var outputs = AgentServerLayout.Resolve(BuildTarget.StandaloneLinux64,
                Path.Combine("builds", "linux", "Bullet Hero.x86_64"));

            Assert.AreEqual(1, outputs.Count);
            Assert.AreEqual("linux-x64", outputs[0].RuntimeId);
            Assert.AreEqual(Path.GetFullPath(Path.Combine("builds", "linux", "Bullet Hero MCP")),
                outputs[0].BinaryPath);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Mac_BothArchitecturesInTheBundleResources()
        {
            var outputs = AgentServerLayout.Resolve(BuildTarget.StandaloneOSX,
                Path.Combine("builds", "mac", "Bullet Hero.app"));
            var resources = Path.Combine("builds", "mac", "Bullet Hero.app", "Contents", "Resources", "mcp");

            Assert.AreEqual(2, outputs.Count);
            Assert.AreEqual("osx-arm64", outputs[0].RuntimeId);
            Assert.AreEqual("osx-x64", outputs[1].RuntimeId);
            Assert.AreEqual(Path.GetFullPath(Path.Combine(resources, "osx-arm64", "Bullet Hero MCP")),
                outputs[0].BinaryPath);
            Assert.AreEqual(Path.GetFullPath(Path.Combine(resources, "osx-x64", "Bullet Hero MCP")),
                outputs[1].BinaryPath);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Mac_AppendsTheBundleExtensionWhenThePathLacksIt()
        {
            var outputs = AgentServerLayout.Resolve(BuildTarget.StandaloneOSX, Path.Combine("builds", "Game"));

            Assert.AreEqual(Path.GetFullPath(Path.Combine("builds", "Game.app", "Contents", "Resources", "mcp",
                "osx-arm64")), outputs[0].Directory);
        }

        [TestCase(BuildTarget.Android)]
        [TestCase(BuildTarget.iOS)]
        [TestCase(BuildTarget.WebGL)]
        [TestCase(BuildTarget.StandaloneWindows)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OtherTargets_CarryNoServer(BuildTarget target)
            => Assert.AreEqual(0, AgentServerLayout.Resolve(target, Path.Combine("builds", "game")).Count);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryBinary_IsWhereTheBuiltPlayerLooks()
        {
            var win = Path.Combine("builds", "win");
            var linux = Path.Combine("builds", "linux");
            var app = Path.Combine("builds", "mac", "Bullet Hero.app");

            AssertFound(BuildTarget.StandaloneWindows64, Path.Combine(win, "Bullet Hero.exe"), AgentOs.Windows,
                Path.Combine(win, "Bullet Hero_Data"), Architecture.X64);
            AssertFound(BuildTarget.StandaloneLinux64, Path.Combine(linux, "Bullet Hero.x86_64"), AgentOs.Linux,
                Path.Combine(linux, "Bullet Hero_Data"), Architecture.X64);
            AssertFound(BuildTarget.StandaloneOSX, app, AgentOs.MacOs, Path.Combine(app, "Contents"),
                Architecture.Arm64);
            AssertFound(BuildTarget.StandaloneOSX, app, AgentOs.MacOs, Path.Combine(app, "Contents"),
                Architecture.X64);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DotNetPath_IsTheEditorsBundledSdkPerHost()
        {
            var contents = Path.GetFullPath(Path.Combine("Unity", "Editor", "Data"));

            Assert.AreEqual(Path.Combine(contents, "DotNetSdk", "dotnet.exe"),
                AgentServerLayout.DotNetPath(contents, true));
            Assert.AreEqual(Path.Combine(contents, "DotNetSdk", "dotnet"),
                AgentServerLayout.DotNetPath(contents, false));
        }

        private static void AssertFound(BuildTarget target, string outputPath, AgentOs os, string dataPath,
            Architecture architecture)
        {
            var expected = AgentServerFiles.InstalledBinary(os, dataPath, architecture);
            var rid = AgentServerFiles.RuntimeId(os, architecture);

            foreach (var output in AgentServerLayout.Resolve(target, outputPath))
                if (output.RuntimeId == rid)
                {
                    Assert.AreEqual(expected, output.BinaryPath, rid);
                    return;
                }

            Assert.Fail($"{target} publishes no {rid} binary.");
        }
    }
}
