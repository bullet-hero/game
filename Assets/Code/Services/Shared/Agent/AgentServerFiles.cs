using System.IO;
using System.Runtime.InteropServices;
using BH.SDK.Agent;

namespace BH.Services.Shared.Agent
{
    // The one owner of where the MCP server sits inside a player: the build step writes it there
    // (Services.Editor's AgentServerLayout) and Copy client config points there (McpClientConfig).

    /// <summary> The MCP server binary's name, runtime identifier and place inside a built player. </summary>
    public static class AgentServerFiles
    {
        /// <summary> The folder holding the server inside a player. </summary>
        public const string Folder = "mcp";

        /// <summary> The server's file name on <paramref name="os"/>, as <c>BH.SDK.Mcp.csproj</c> names it.
        /// </summary>
        public static string BinaryName(AgentOs os) => os == AgentOs.Windows ? "bh-mcp.exe" : "bh-mcp";

        /// <summary> The .NET runtime identifier of <paramref name="os"/> and
        /// <paramref name="architecture"/>. </summary>
        public static string RuntimeId(AgentOs os, Architecture architecture)
        {
            var prefix = os == AgentOs.Windows ? "win" : os == AgentOs.MacOs ? "osx" : "linux";
            return prefix + (architecture == Architecture.Arm64 ? "-arm64" : "-x64");
        }

        /// <summary> The server's folder relative to the player root: the folder holding the executable,
        /// or the <c>.app</c> bundle on macOS, where every runtime identifier has its own folder. </summary>
        public static string RelativeDirectory(AgentOs os, string runtimeId)
            => os == AgentOs.MacOs ? Path.Combine("Contents", "Resources", Folder, runtimeId) : Folder;

        /// <summary> The server inside a running player, from its <c>Application.dataPath</c>: the player
        /// root is the data folder's parent on every OS (<c>Game_Data</c>, <c>Game.app/Contents</c>).
        /// </summary>
        public static string InstalledBinary(AgentOs os, string dataPath, Architecture architecture)
            => Path.GetFullPath(Path.Combine(dataPath, "..",
                RelativeDirectory(os, RuntimeId(os, architecture)), BinaryName(os)));
    }
}
