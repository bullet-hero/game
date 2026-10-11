using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using BH.SDK.Agent;
using BH.Services.Shared.Agent;
using UnityEditor;

namespace BH.Services.Editor.Build
{
    /// <summary> One server binary a build carries: its runtime identifier and where it goes. </summary>
    public readonly struct AgentServerOutput
    {
        /// <summary> The .NET runtime identifier passed to <c>dotnet publish -r</c>. </summary>
        public readonly string RuntimeId;

        /// <summary> The folder the binary is written into. </summary>
        public readonly string Directory;

        /// <summary> The binary's full path inside <see cref="Directory"/>. </summary>
        public readonly string BinaryPath;

        public AgentServerOutput(string runtimeId, string directory, string binaryName)
        {
            RuntimeId = runtimeId;
            Directory = directory;
            BinaryPath = Path.Combine(directory, binaryName);
        }
    }

    // Pure: the build target and the build's output path in, folders out. Where a player looks is
    // Services.Shared's AgentServerFiles, which this resolves against - one owner for both sides.

    /// <summary> Which MCP server binaries a player build carries, and where each one goes. </summary>
    public static class AgentServerLayout
    {
        private const string AppBundleExtension = ".app";

        /// <summary> The OS whose server a build for <paramref name="target"/> carries; false for every
        /// target that carries none (mobile, consoles, the web). </summary>
        public static bool TryGetOs(BuildTarget target, out AgentOs os)
        {
            switch (target)
            {
                case BuildTarget.StandaloneWindows64:
                    os = AgentOs.Windows;
                    return true;
                case BuildTarget.StandaloneLinux64:
                    os = AgentOs.Linux;
                    return true;
                case BuildTarget.StandaloneOSX:
                    os = AgentOs.MacOs;
                    return true;
                default:
                    os = default;
                    return false;
            }
        }

        /// <summary> The binaries a build for <paramref name="target"/> written to
        /// <paramref name="outputPath"/> carries; empty for a target that carries none. </summary>
        public static IReadOnlyList<AgentServerOutput> Resolve(BuildTarget target, string outputPath)
        {
            if (!TryGetOs(target, out var os)) return Array.Empty<AgentServerOutput>();

            var root = PlayerRoot(os, outputPath);
            var binary = AgentServerFiles.BinaryName(os);
            var outputs = new List<AgentServerOutput>();

            foreach (var architecture in Architectures(os))
            {
                var rid = AgentServerFiles.RuntimeId(os, architecture);
                var relative = AgentServerFiles.RelativeDirectory(os, rid);
                var directory = Path.GetFullPath(Path.Combine(root, relative));
                outputs.Add(new AgentServerOutput(rid, directory, binary));
            }

            return outputs;
        }

        /// <summary> The player root of a build: the folder holding the executable, or the <c>.app</c>
        /// bundle on macOS (Unity appends the extension when the path lacks it). </summary>
        public static string PlayerRoot(AgentOs os, string outputPath)
        {
            var path = Path.GetFullPath(outputPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (os != AgentOs.MacOs) return Path.GetDirectoryName(path);

            return path.EndsWith(AppBundleExtension, StringComparison.OrdinalIgnoreCase)
                ? path
                : path + AppBundleExtension;
        }

        /// <summary> The <c>dotnet</c> bundled with the Editor, under
        /// <c>EditorApplication.applicationContentsPath</c>. </summary>
        public static string DotNetPath(string applicationContentsPath, bool windowsHost)
            => Path.GetFullPath(Path.Combine(applicationContentsPath, "DotNetSdk",
                windowsHost ? "dotnet.exe" : "dotnet"));

        // A macOS build carries both, so one bundle serves Apple silicon and Intel alike.
        private static Architecture[] Architectures(AgentOs os)
            => os == AgentOs.MacOs
                ? new[] { Architecture.Arm64, Architecture.X64 }
                : new[] { Architecture.X64 };
    }
}
