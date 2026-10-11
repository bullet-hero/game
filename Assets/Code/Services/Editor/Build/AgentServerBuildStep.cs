using System;
using System.Collections.Generic;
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
    // Preprocess only checks: a postprocess failure cannot stop the player being written, so whatever can
    // be known before the build is refused there. Layout and trim rule: Docs/Architecture/LEVEL_MCP.md.

    /// <summary> Publishes the MCP server into every PC player build with the Editor's own <c>dotnet</c>.
    /// </summary>
    public sealed class AgentServerBuildStep : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        /// <summary> How long one <c>dotnet publish</c> may run, a cold NuGet restore included. </summary>
        public static readonly TimeSpan PublishTimeout = TimeSpan.FromMinutes(10);

        // Lines of tool output quoted in the exception; the whole output goes to the log.
        private const int QuotedOutputLines = 30;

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
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            var result = report.summary.result;
            if (result == BuildResult.Failed || result == BuildResult.Cancelled) return;

            var outputs = AgentServerLayout.Resolve(report.summary.platform, report.summary.outputPath);
            foreach (var output in outputs) Publish(output, report.summary.outputPath);
        }

        // Published into Temp and only the binary copied: the publish folder also holds a .pdb and the
        // SDK's XML docs, and a stale binary from an earlier publish must never be the one shipped.
        private static void Publish(AgentServerOutput output, string playerPath)
        {
            var root = ProjectRoot();
            var staging = Path.Combine(root, "Temp", "AgentServer", output.RuntimeId);
            if (Directory.Exists(staging)) Directory.Delete(staging, true);

            // No -p: flags (the csproj sets the shipped shape whenever -r is given); no build servers,
            // whose node processes would outlive the call holding the redirected streams open.
            var arguments = $"publish \"{Path.Combine(root, AgentServerFiles.ProjectFile)}\" " +
                            $"-c Release -r {output.RuntimeId} " +
                            $"-o \"{staging}\" --disable-build-servers";
            var run = Run(DotNet(), arguments, root);

            var published = Path.Combine(staging, Path.GetFileName(output.BinaryPath));
            if (run.ExitCode != 0 || !File.Exists(published))
                Fail(output, playerPath, run.TimedOut
                    ? $"timed out after {PublishTimeout.TotalMinutes} minutes"
                    : run.ExitCode != 0 ? $"exit code {run.ExitCode}" : $"no {published} was produced",
                    arguments, run.Output);

            Directory.CreateDirectory(output.Directory);
            File.Copy(published, output.BinaryPath, true);
            BHLogger.Log($"[Build] MCP server {output.RuntimeId} -> {output.BinaryPath}");
        }

        private static void Fail(AgentServerOutput output, string playerPath, string reason, string arguments,
            IReadOnlyList<string> lines)
        {
            var message =
                $"[Build] The MCP server failed to publish for {output.RuntimeId} ({reason}). The player is " +
                $"already written at {playerPath} but carries no MCP server, so this build is marked failed. " +
                $"Command: dotnet {arguments}";

            BHLogger.LogError(message + "\n" + string.Join("\n", lines));

            var tail = new StringBuilder(message).Append("\nLast output:");
            for (var i = Math.Max(0, lines.Count - QuotedOutputLines); i < lines.Count; i++)
                tail.Append('\n').Append(lines[i]);

            throw new BuildFailedException(tail.ToString());
        }

        private static ProcessRun Run(string fileName, string arguments, string workingDirectory)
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

            using var process = new Process { StartInfo = info };
            process.OutputDataReceived += (_, e) => Collect(lines, e.Data);
            process.ErrorDataReceived += (_, e) => Collect(lines, e.Data);

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            if (!process.WaitForExit((int)PublishTimeout.TotalMilliseconds))
            {
                try { process.Kill(); }
                catch (InvalidOperationException) { }

                return new ProcessRun(-1, true, Snapshot(lines));
            }

            // The parameterless wait also drains the redirected streams.
            process.WaitForExit();
            return new ProcessRun(process.ExitCode, false, Snapshot(lines));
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

        private static string DotNet() => AgentServerLayout.DotNetPath(EditorApplication.applicationContentsPath,
            Application.platform == RuntimePlatform.WindowsEditor);

        private static string ProjectRoot() => Directory.GetParent(Application.dataPath).FullName;

        private readonly struct ProcessRun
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
