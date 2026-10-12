using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using BH.Services.Shared.Agent;
using BH.Shared.Logging;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BH.Services.Editor.Build
{
    // Preprocess checks and publishes: a postprocess failure cannot stop the player being written.
    // Postprocess only copies, since a macOS bundle exists only then. Layout: Docs/Architecture/LEVEL_MCP.md.

    /// <summary> Publishes the MCP server into every PC player build with the Editor's own <c>dotnet</c>.
    /// </summary>
    public sealed class AgentServerBuildStep : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        /// <summary> How long one <c>dotnet publish</c> may run, a cold NuGet restore included. </summary>
        public static readonly TimeSpan PublishTimeout = TimeSpan.FromMinutes(10);

        // Lines of tool output quoted in the exception; the whole output goes to the log.
        private const int QuotedOutputLines = 30;

        // How long a killed server gets to release its binary before the copy over it.
        private const int StopWaitMilliseconds = 5000;

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var outputs = AgentServerLayout.Resolve(report.summary.platform, report.summary.outputPath);
            if (outputs.Count == 0) return;

            var dotnet = DotNet();
            if (!File.Exists(dotnet))
                throw new BuildFailedException(
                    $"The MCP server is published with the Editor's bundled dotnet, which is missing: {dotnet}. " +
                    "Reinstall this Editor version, or build a target that carries no server.");

            var project = Path.Combine(ProjectRoot(), AgentServerFiles.ProjectFile);
            if (!File.Exists(project))
                throw new BuildFailedException(
                    $"The MCP server project is missing: {project}. Run: git submodule update --init " +
                    AgentServerFiles.RepositoryFolder);

            // Without it the server would compile against its own BH.SDK submodule, not this game's SDK.
            var hostProps = Path.Combine(ProjectRoot(), AgentServerFiles.HostPropsFile);
            if (!File.Exists(hostProps))
                throw new BuildFailedException(
                    $"{hostProps} is missing: the MCP server would not compile against this project's SDK.");

            foreach (var output in outputs) Publish(output);
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            var result = report.summary.result;
            if (result == BuildResult.Failed || result == BuildResult.Cancelled) return;

            var outputs = AgentServerLayout.Resolve(report.summary.platform, report.summary.outputPath);
            foreach (var output in outputs) Install(output);
        }

        private static string Staging(AgentServerOutput output)
            => Path.Combine(ProjectRoot(), "Temp", "AgentServer", output.RuntimeId);

        private static string Published(AgentServerOutput output)
            => Path.Combine(Staging(output), Path.GetFileName(output.BinaryPath));

        // Published into Temp and only the binary copied: the publish folder also holds a .pdb and the
        // SDK's XML docs, and a stale binary from an earlier publish must never be the one shipped.
        private static void Publish(AgentServerOutput output)
        {
            var root = ProjectRoot();
            var staging = Staging(output);
            if (Directory.Exists(staging)) Directory.Delete(staging, true);

            // No -p: flags (the csproj sets the shipped shape whenever -r is given); no build servers,
            // whose node processes would outlive the call holding the redirected streams open.
            var arguments = $"publish \"{Path.Combine(root, AgentServerFiles.ProjectFile)}\" " +
                            $"-c Release -r {output.RuntimeId} " +
                            $"-o \"{staging}\" --disable-build-servers";
            var run = Run(DotNet(), arguments, root);

            var published = Published(output);
            if (run.ExitCode != 0 || !File.Exists(published))
                Fail(output, run.TimedOut
                        ? $"timed out after {PublishTimeout.TotalMinutes} minutes"
                        : run.ExitCode != 0
                            ? $"exit code {run.ExitCode}"
                            : $"no {published} was produced",
                    arguments, run.Output);
        }

        private static void Install(AgentServerOutput output)
        {
            var published = Published(output);
            if (!File.Exists(published))
                throw new BuildFailedException(
                    $"[Build] The MCP server published before the build is gone: {published}. The player is " +
                    "written but carries no MCP server, so this build is marked failed.");

            Directory.CreateDirectory(output.Directory);
            StopRunning(output.BinaryPath);
            if (File.Exists(output.BinaryPath)) File.Delete(output.BinaryPath);

            File.Copy(published, output.BinaryPath, true);
            BHLogger.Log($"[Build] MCP server {output.RuntimeId} -> {output.BinaryPath}");
        }

        // A client's server running from the build folder locks the binary on Windows, so it is killed; the
        // client reconnects to get the new one.

        /// <summary> Kills every process running <paramref name="binaryPath"/> itself. </summary>
        private static void StopRunning(string binaryPath)
        {
            var full = Path.GetFullPath(binaryPath);
            foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(full)))
            {
                using (process)
                {
                    try
                    {
                        var path = process.MainModule?.FileName;
                        if (path == null ||
                            !string.Equals(Path.GetFullPath(path), full, StringComparison.OrdinalIgnoreCase))
                            continue;

                        var pid = process.Id;
                        process.Kill();
                        process.WaitForExit(StopWaitMilliseconds);
                        BHLogger.Log($"[Build] Stopped the MCP server pid {pid} running {full}");
                    }
                    catch (Exception e) when (e is Win32Exception || e is InvalidOperationException ||
                                              e is NotSupportedException)
                    {
                        // Exited meanwhile, or not ours to inspect.
                    }
                }
            }
        }

        private static void Fail(AgentServerOutput output, string reason, string arguments,
            IReadOnlyList<string> lines)
        {
            var message =
                $"[Build] The MCP server failed to publish for {output.RuntimeId} ({reason}), so the player " +
                $"was not built. Command: dotnet {arguments}";

            BHLogger.LogError(message + "\n" + string.Join("\n", lines));

            var tail = new StringBuilder(message).Append("\nLast output:");
            for (var i = Math.Max(0, lines.Count - QuotedOutputLines); i < lines.Count; i++)
                tail.Append('\n').Append(lines[i]);

            throw new BuildFailedException(tail.ToString());
        }

        /// <summary> Runs a tool to its end or the publish timeout, collecting its output;
        /// <paramref name="pathPrefix"/> goes first on its <c>PATH</c>. </summary>
        public static ProcessRun Run(string fileName, string arguments, string workingDirectory,
            string pathPrefix = null)
        {
            var lines = new List<string>();
            var info = new ProcessStartInfo(fileName, arguments)
            {
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            info.EnvironmentVariables["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
            info.EnvironmentVariables["DOTNET_NOLOGO"] = "1";
            info.EnvironmentVariables["MSBUILDDISABLENODEREUSE"] = "1";
            if (pathPrefix != null) PrependPath(info, pathPrefix);

            using var process = new Process { StartInfo = info };
            process.OutputDataReceived += (_, e) => Collect(lines, e.Data);
            process.ErrorDataReceived += (_, e) => Collect(lines, e.Data);

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            if (!process.WaitForExit((int)PublishTimeout.TotalMilliseconds))
            {
                try
                {
                    process.Kill();
                }
                catch (InvalidOperationException)
                {
                }

                return new ProcessRun(-1, true, Snapshot(lines));
            }

            // The parameterless wait also drains the redirected streams.
            process.WaitForExit();
            return new ProcessRun(process.ExitCode, false, Snapshot(lines));
        }

        // The Editor's dictionary is case-sensitive while Windows spells it "Path": writing "PATH" beside it
        // leaves two, and the child keeps one of them. Every spelling goes, one full value is written.
        private static void PrependPath(ProcessStartInfo info, string prefix)
        {
            var current = Environment.GetEnvironmentVariable("PATH");
            var spellings = new List<string>();
            foreach (string key in info.EnvironmentVariables.Keys)
                if (string.Equals(key, "PATH", StringComparison.OrdinalIgnoreCase))
                    spellings.Add(key);

            foreach (var key in spellings) info.EnvironmentVariables.Remove(key);
            info.EnvironmentVariables["PATH"] = prefix + Path.PathSeparator + current;
        }

        private static void Collect(List<string> lines, string line)
        {
            if (line == null) return;
            lock (lines) lines.Add(line);
        }

        private static List<string> Snapshot(List<string> lines)
        {
            lock (lines) return new List<string>(lines);
        }

        internal static string DotNet() => AgentServerLayout.DotNetPath(EditorApplication.applicationContentsPath,
            Application.platform == RuntimePlatform.WindowsEditor);

        internal static string ProjectRoot() => Directory.GetParent(Application.dataPath).FullName;

        /// <summary> What <see cref="Run"/> saw: the exit code, a timeout, every output line. </summary>
        public readonly struct ProcessRun
        {
            public readonly int ExitCode;
            public readonly bool TimedOut;
            public readonly List<string> Output;

            public ProcessRun(int exitCode, bool timedOut, List<string> output)
            {
                ExitCode = exitCode;
                TimedOut = timedOut;
                Output = output;
            }
        }
    }
}