using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BH.SDK.Agent;
using BH.Services.Shared.Build;
using UnityEditor;

namespace BH.Services.Editor.Build
{
    /// <summary> One uninstaller binary a build carries: its runtime identifier and its file name. </summary>
    public readonly struct UninstallerBinary
    {
        /// <summary> The .NET runtime identifier passed to <c>dotnet publish -r</c>. </summary>
        public readonly string RuntimeId;

        /// <summary> Its name beside the player. </summary>
        public readonly string FileName;

        public UninstallerBinary(string runtimeId, string fileName)
        {
            RuntimeId = runtimeId;
            FileName = fileName;
        }
    }

    // Pure: the build target, the channel and the output path in, names out. The manifest's shape is
    // BH.UNINS's UninstallManifest; the two change together.

    /// <summary> Which builds carry the uninstaller (BH.UNINS), where it goes and what its manifest lists.
    /// </summary>
    public static class UninstallerLayout
    {
        /// <summary> The uninstaller's project folder, relative to the project root. </summary>
        public const string RepositoryFolder = "BH.UNINS";

        /// <summary> The uninstaller project, relative to the project root. </summary>
        public const string ProjectFile = RepositoryFolder + "/BH.UNINS.csproj";

        /// <summary> The published binary's name without extension, as the csproj's <c>AssemblyName</c>
        /// gives it. </summary>
        public const string BaseName = "unins";

        /// <summary> The manifest beside the uninstaller. </summary>
        public const string ManifestName = "unins.json";

        // Unity writes these next to the player and says itself they are not to be shipped.
        private static readonly string[] NotShippedSuffixes =
        {
            "_BurstDebugInformation_DoNotShip", "_BackUpThisFolder_ButDontShipItWithYourGame",
        };

        /// <summary> Whether a build carries the uninstaller: a PC build of the Independent channel. A
        /// store build is removed by its store. </summary>
        public static bool Applies(BuildTarget target, GameDistributionChannel channel)
            => AgentServerLayout.TryGetOs(target, out _) && channel == GameDistributionChannel.Independent;

        /// <summary> The uninstaller binaries of <paramref name="target"/>: both architectures on macOS, since
        /// one bundle serves Apple silicon and Intel alike. </summary>
        public static IReadOnlyList<UninstallerBinary> Binaries(BuildTarget target)
        {
            if (!AgentServerLayout.TryGetOs(target, out var os)) return Array.Empty<UninstallerBinary>();

            switch (os)
            {
                case AgentOs.Windows:
                    return new[] { new UninstallerBinary("win-x64", BaseName + ".exe") };
                case AgentOs.MacOs:
                    return new[]
                    {
                        new UninstallerBinary("osx-arm64", BaseName), new UninstallerBinary("osx-x64", BaseName + "-x64"),
                    };
                default:
                    return new[] { new UninstallerBinary("linux-x64", BaseName) };
            }
        }

        /// <summary> The folder the uninstaller goes into: the folder holding the executable, or the one
        /// holding the <c>.app</c> bundle on macOS. </summary>
        public static string Folder(BuildTarget target, string outputPath)
        {
            AgentServerLayout.TryGetOs(target, out var os);
            var root = AgentServerLayout.PlayerRoot(os, outputPath);
            return os == AgentOs.MacOs ? Path.GetDirectoryName(root) : root;
        }

        /// <summary> What the uninstaller removes: the <c>.app</c> bundle on macOS, else every name in the
        /// player's folder but the uninstaller's own files and what Unity marks as not shipped. </summary>
        public static List<string> Entries(BuildTarget target, string outputPath, IEnumerable<string> folderNames)
        {
            AgentServerLayout.TryGetOs(target, out var os);
            if (os == AgentOs.MacOs)
                return new List<string> { Path.GetFileName(AgentServerLayout.PlayerRoot(os, outputPath)) };

            var own = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ManifestName };
            foreach (var binary in Binaries(target)) own.Add(binary.FileName);

            var entries = new List<string>();
            foreach (var name in folderNames)
            {
                if (own.Contains(name) || IsNotShipped(name)) continue;
                entries.Add(name);
            }

            entries.Sort(StringComparer.Ordinal);
            return entries;
        }

        /// <summary> The manifest text: <c>{ "product", "entries", "uninstaller" }</c>. </summary>
        public static string ManifestJson(string product, IReadOnlyList<string> entries,
            IReadOnlyList<UninstallerBinary> binaries)
        {
            var json = new StringBuilder("{\n  \"product\": ").Append(Quote(product)).Append(",\n  \"entries\": [");
            for (var i = 0; i < entries.Count; i++) json.Append(i == 0 ? "" : ", ").Append(Quote(entries[i]));

            json.Append("],\n  \"uninstaller\": [");
            for (var i = 0; i < binaries.Count; i++)
                json.Append(i == 0 ? "" : ", ").Append(Quote(binaries[i].FileName));

            return json.Append("]\n}\n").ToString();
        }

        private static bool IsNotShipped(string name)
        {
            foreach (var suffix in NotShippedSuffixes)
                if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return true;

            return false;
        }

        private static string Quote(string text)
        {
            var quoted = new StringBuilder("\"");
            foreach (var c in text)
            {
                if (c == '"' || c == '\\') quoted.Append('\\').Append(c);
                else if (c < ' ') quoted.Append("\\u").Append(((int)c).ToString("x4"));
                else quoted.Append(c);
            }

            return quoted.Append('"').ToString();
        }
    }
}
