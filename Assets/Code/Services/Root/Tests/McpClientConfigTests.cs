using System.IO;
using System.Runtime.InteropServices;
using BH.SDK.Agent;
using BH.Services.Root.Utils;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    /// <summary> McpClientConfig: where the server binary is per OS, and the JSON a client takes. </summary>
    public class McpClientConfigTests
    {
        [TestCase(AgentOs.Windows, Architecture.X64, "win-x64")]
        [TestCase(AgentOs.Linux, Architecture.X64, "linux-x64")]
        [TestCase(AgentOs.MacOs, Architecture.Arm64, "osx-arm64")]
        [TestCase(AgentOs.MacOs, Architecture.X64, "osx-x64")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RuntimeId_NamesOsAndArchitecture(AgentOs os, Architecture architecture, string expected)
            => Assert.AreEqual(expected, McpClientConfig.RuntimeId(os, architecture));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BuildCommand_SitsBesideTheExecutableOnWindowsAndLinux()
        {
            var data = Path.GetFullPath(Path.Combine("game", "Bullet Hero_Data"));

            Assert.AreEqual(Path.GetFullPath(Path.Combine("game", "Bullet Hero MCP.exe")),
                McpClientConfig.BuildCommand(AgentOs.Windows, data, Architecture.X64));
            Assert.AreEqual(Path.GetFullPath(Path.Combine("game", "Bullet Hero MCP")),
                McpClientConfig.BuildCommand(AgentOs.Linux, data, Architecture.X64));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BuildCommand_LivesInTheBundleResourcesOnMac()
        {
            var data = Path.GetFullPath(Path.Combine("Game.app", "Contents"));

            Assert.AreEqual(Path.GetFullPath(Path.Combine("Game.app", "Contents", "Resources", "mcp",
                    "osx-arm64", "Bullet Hero MCP")),
                McpClientConfig.BuildCommand(AgentOs.MacOs, data, Architecture.Arm64));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EditorCommand_PointsAtThePublishFolder()
        {
            var root = Path.GetFullPath("project");
            var expected = Path.GetFullPath(Path.Combine("project", "Assets", "Plugins", "BH.SDK", "Mcp~",
                "bin~", "publish", "win-x64", "Bullet Hero MCP.exe"));

            Assert.AreEqual(expected, McpClientConfig.EditorCommand(AgentOs.Windows, root, Architecture.X64));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Json_EscapesBackslashesAndCarriesBothPaths()
        {
            var json = McpClientConfig.Json("C:\\Game\\Bullet Hero MCP.exe", "C:\\Users\\a\\endpoint.json");

            StringAssert.Contains("\"bullet-hero\"", json);
            StringAssert.Contains("\"command\": \"C:\\\\Game\\\\Bullet Hero MCP.exe\"", json);
            StringAssert.Contains("\"args\": [\"--endpoint\", \"C:\\\\Users\\\\a\\\\endpoint.json\"]", json);
        }
    }
}
