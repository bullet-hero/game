using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using BH.SDK.Agent;

namespace BH.Services.Root.Utils
{
    // Pure on purpose: every input is a parameter, so a test can name any OS and any folder. The JSON
    // is written by hand because this assembly's tests cannot see Newtonsoft.

    /// <summary> Where the MCP server binary is and the client config that launches it. </summary>
    public static class McpClientConfig
    {
        /// <summary> The key the server takes inside a client's <c>mcpServers</c>. </summary>
        public const string ServerName = "bullet-hero";

        /// <summary> The server's file name on <paramref name="os"/>. </summary>
        public static string BinaryName(AgentOs os) => os == AgentOs.Windows ? "bh-mcp.exe" : "bh-mcp";

        /// <summary> The .NET runtime identifier of <paramref name="os"/> and <paramref name="architecture"/>.
        /// </summary>
        public static string RuntimeId(AgentOs os, Architecture architecture)
        {
            var prefix = os == AgentOs.Windows ? "win" : os == AgentOs.MacOs ? "osx" : "linux";
            return prefix + (architecture == Architecture.Arm64 ? "-arm64" : "-x64");
        }

        /// <summary> The server inside a build: beside the executable, or in the app bundle on macOS. </summary>
        public static string BuildCommand(AgentOs os, string dataPath, Architecture architecture)
        {
            var binary = BinaryName(os);

            return os == AgentOs.MacOs
                ? Path.GetFullPath(Path.Combine(dataPath, "Resources", "mcp", RuntimeId(os, architecture), binary))
                : Path.GetFullPath(Path.Combine(dataPath, "..", "mcp", binary));
        }

        /// <summary> The server as the development publish command leaves it, under the project folder.
        /// </summary>
        public static string EditorCommand(AgentOs os, string projectRoot, Architecture architecture)
            => Path.GetFullPath(Path.Combine(projectRoot, "Assets", "Plugins", "BH.SDK", "Mcp~", "bin~",
                "publish", RuntimeId(os, architecture), BinaryName(os)));

        /// <summary> The client config JSON that launches <paramref name="command"/> against
        /// <paramref name="endpointPath"/>. </summary>
        public static string Json(string command, string endpointPath)
        {
            var builder = new StringBuilder();
            builder.Append("{\n  \"mcpServers\": {\n    \"").Append(ServerName).Append("\": {\n");
            builder.Append("      \"command\": \"").Append(Escape(command)).Append("\",\n");
            builder.Append("      \"args\": [\"--endpoint\", \"").Append(Escape(endpointPath)).Append("\"]\n");
            builder.Append("    }\n  }\n}");
            return builder.ToString();
        }

        private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
