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
        /// <summary> The server's name: its file name without extension, as <c>BH.MCP.csproj</c>'s
        /// <c>AssemblyName</c> gives it. </summary>
        public const string ProductName = "Bullet Hero MCP";

        /// <summary> The server's repository (submodule <c>bullet-hero/mcp</c>), relative to the project root.
        /// </summary>
        public const string RepositoryFolder = "BH.MCP";

        /// <summary> The server project, relative to the project root. </summary>
        public const string ProjectFile = RepositoryFolder + "/BH.MCP.csproj";

        /// <summary> The file in the project root that points the server at the game's own SDK (BhSdkDir).
        /// </summary>
        public const string HostPropsFile = "BH.MCP.host.props";

        /// <summary> The folder grouping the per-architecture servers inside a macOS bundle. </summary>
        public const string MacFolder = "mcp";

        /// <summary> The server's file name on <paramref name="os"/>. </summary>
        public static string BinaryName(AgentOs os) => os == AgentOs.Windows ? ProductName + ".exe" : ProductName;

        /// <summary> The .NET runtime identifier of <paramref name="os"/> and
        /// <paramref name="architecture"/>. </summary>
        public static string RuntimeId(AgentOs os, Architecture architecture)
        {
            var prefix = os == AgentOs.Windows ? "win" : os == AgentOs.MacOs ? "osx" : "linux";
            return prefix + (architecture == Architecture.Arm64 ? "-arm64" : "-x64");
        }

        /// <summary> The server's folder relative to the player root: the root itself (the folder holding
        /// the executable), or a folder per runtime identifier inside the <c>.app</c> bundle on macOS.
        /// </summary>
        public static string RelativeDirectory(AgentOs os, string runtimeId)
            => os == AgentOs.MacOs ? Path.Combine("Contents", "Resources", MacFolder, runtimeId) : string.Empty;

        /// <summary> The server inside a running player, from its <c>Application.dataPath</c>: the player
        /// root is the data folder's parent on every OS (<c>Game_Data</c>, <c>Game.app/Contents</c>).
        /// </summary>
        public static string InstalledBinary(AgentOs os, string dataPath, Architecture architecture)
            => Path.GetFullPath(Path.Combine(dataPath, "..",
                RelativeDirectory(os, RuntimeId(os, architecture)), BinaryName(os)));
    }
}
