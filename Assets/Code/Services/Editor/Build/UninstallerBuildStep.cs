using System.IO;
using System.Linq;
using System;
using BH.Shared.Logging;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BH.Services.Editor.Build
{
    // Publishes before the player like the MCP server (a failure there still stops the build), copies and
    // writes the manifest after it, last, so the manifest lists every file the other steps added.

    /// <summary> Puts the uninstaller (BH.UNINS) and its manifest beside an Independent PC player. </summary>
    public sealed class UninstallerBuildStep : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder => 100;

        public void OnPreprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (!UninstallerLayout.Applies(target, BuildSpecCatalog.ResolveChannel(target))) return;

            var dotnet = AgentServerBuildStep.DotNet();
            if (!File.Exists(dotnet))
                throw new BuildFailedException(
                    $"The uninstaller is published with the Editor's bundled dotnet, which is missing: {dotnet}.");

            var root = AgentServerBuildStep.ProjectRoot();
            var project = Path.Combine(root, UninstallerLayout.ProjectFile);
            if (!File.Exists(project))
                throw new BuildFailedException($"The uninstaller project is missing: {project}.");

            foreach (var binary in UninstallerLayout.Binaries(target)) Publish(root, project, dotnet, binary);
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            var summary = report.summary;
            if (summary.result == BuildResult.Failed || summary.result == BuildResult.Cancelled) return;
            if (!UninstallerLayout.Applies(summary.platform, BuildSpecCatalog.ResolveChannel(summary.platform)))
                return;

            var folder = UninstallerLayout.Folder(summary.platform, summary.outputPath);
            var binaries = UninstallerLayout.Binaries(summary.platform);
            foreach (var binary in binaries)
            {
                var published = Published(AgentServerBuildStep.ProjectRoot(), binary);
                if (!File.Exists(published))
                    throw new BuildFailedException(
                        $"[Build] The uninstaller published before the build is gone: {published}. The player is " +
                        "written but carries no uninstaller, so this build is marked failed.");

                File.Copy(published, Path.Combine(folder, binary.FileName), true);
            }

            var names = Directory.EnumerateFileSystemEntries(folder).Select(Path.GetFileName);
            var entries = UninstallerLayout.Entries(summary.platform, summary.outputPath, names);
            File.WriteAllText(Path.Combine(folder, UninstallerLayout.ManifestName),
                UninstallerLayout.ManifestJson(PlayerSettings.productName, entries, binaries));

            BHLogger.Log($"[Build] Uninstaller -> {folder} ({entries.Count} entries listed)");
        }

        private static string Staging(string root, UninstallerBinary binary)
            => Path.Combine(root, "Temp", "Uninstaller", binary.RuntimeId);

        // The publish names the binary after the csproj's AssemblyName.
        private static string Published(string root, UninstallerBinary binary)
            => Path.Combine(Staging(root, binary),
                binary.RuntimeId.StartsWith("win") ? UninstallerLayout.BaseName + ".exe" : UninstallerLayout.BaseName);

        private static void Publish(string root, string project, string dotnet, UninstallerBinary binary)
        {
            var staging = Staging(root, binary);
            if (Directory.Exists(staging)) Directory.Delete(staging, true);

            var aot = IsNative(binary);
            var arguments = $"publish \"{project}\" -c Release -r {binary.RuntimeId} -o \"{staging}\" " +
                            "--disable-build-servers" + (aot ? " -p:PublishAot=true" : "");
            var run = AgentServerBuildStep.Run(dotnet, arguments, root, aot ? VsWhereFolder() : null);
            if (run.ExitCode == 0 && File.Exists(Published(root, binary))) return;

            var reason = run.TimedOut ? "timed out" : $"exit code {run.ExitCode}";
            BHLogger.LogError($"[Build] dotnet {arguments}\n" + string.Join("\n", run.Output));
            throw new BuildFailedException(
                $"[Build] The uninstaller failed to publish for {binary.RuntimeId} ({reason}), so the player was " +
                $"not built. The whole output is in the console. Last line: {run.Output.LastOrDefault()}" +
                (aot ? " A native publish links with MSVC, the same C++ tools an IL2CPP Windows build needs." : ""));
        }

        // NativeAOT cannot cross the host OS, so only a Windows Editor builds the Windows binary natively.
        private static bool IsNative(UninstallerBinary binary)
            => binary.RuntimeId.StartsWith("win") && Application.platform == RuntimePlatform.WindowsEditor;

        // The native linker finds MSVC through vswhere, called by name, which the Visual Studio installer
        // keeps here rather than on PATH.
        private static string VsWhereFolder()
            => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Microsoft Visual Studio", "Installer");
    }
}
