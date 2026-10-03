using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BH.Services.Shared.Build;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BH.Services.Editor.Build
{
    // The second half of the Steam plugin gate: what `SteamPluginGate` promised, checked against the
    // artifact that actually shipped.
    //
    // IT EXISTS BECAUSE THE FIRST HALF IS UNVERIFIABLE FROM INSIDE. `SetIncludeInBuildDelegate` is
    // consulted by native code and reports nothing, its registrations are wiped by every domain
    // reload, and a plugin imported after the last one was never registered at all - so every way it
    // can stop working looks exactly like it working. The output folder is the only place the
    // question has a factual answer, and asking there costs one directory walk.
    //
    // IT CHECKS BOTH DIRECTIONS, and the second one is not symmetry for its own sake. A Steam build
    // that ships WITHOUT `steam_api64.dll` is the worse of the two failures: the store build is the
    // one nobody test-runs from the Editor, and its symptom is a `DllNotFoundException` in front of
    // a player rather than a byte of dead weight in front of a reviewer. An inverted predicate or a
    // channel that stopped resolving produces exactly that, and produces it silently.
    //
    // THE PRESENCE CHECK IS "AT LEAST ONE", never "every one". Which files Unity copies is its own
    // decision - architecture, scripting backend and the `.lib` import stubs that exist only at link
    // time all move it - so demanding a particular set would fail correct builds. One native present
    // is enough to prove the gate opened; zero is the failure worth refusing a build over.
    //
    // REMOVAL IS A WARNING, NOT A FAILURE. By the time this runs the file is deleted and the player
    // is correct, so refusing the build would discard a good artifact over a defect that has already
    // been repaired. What it must not do is stay quiet: a non-zero removal count means the in-editor
    // gate did not cover those plugins, and that is a thing to go and fix. A file that could not be
    // removed IS a failure - the build then contains what it claims not to.
    //
    // ON macOS IT RUNS BEFORE ANY EXTERNAL SIGNING and must keep doing so: removing a file from a
    // signed `.app` invalidates the signature, so a codesign/notarize step has to stay downstream of
    // Unity's own post-processing.

    /// <summary> Checks a finished build against the Steam plugin gate's promise. </summary>
    public class SteamPluginBuildVerifier : IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            // A build that already failed or was cancelled has its own error to read, and its output
            // is half-written - the same guard BuildSpecSceneProcessor applies.
            var result = report.summary.result;
            if (result == BuildResult.Failed || result == BuildResult.Cancelled) return;

            var root = SteamPluginPolicy.ResolveContentRoot(report.summary.outputPath);
            if (root == null) return;

            var channel = BuildSpecCatalog.ResolveChannel(report.summary.platform);
            var include = SteamPluginPolicy.IncludeInBuild(channel);

            foreach (var pluginRoot in SteamPluginPolicy.PluginRoots)
            {
                var names = SteamPluginCatalog.NativeFileNames(pluginRoot);
                if (names.Count == 0) continue; // The SDK is not installed - there is nothing to promise.

                var found = Find(root, names);
                if (include) Require(found, root, pluginRoot);
                else Strip(found, root, names, channel);
            }
        }

        // Failing here cannot unmake the binary - there is no callback between the last file written
        // and the output - so this only refuses to call the build a success. That is enough: a failed
        // build is not uploaded, and the alternative is a green Steam build that cannot init Steam.
        private static void Require(List<string> found, string root, string pluginRoot)
        {
            if (found.Count > 0)
            {
                Debug.Log($"[Build] Steam-only natives from '{pluginRoot}' shipped: {Describe(found, root)}");
                return;
            }

            throw new BuildFailedException(
                $"A Steam build shipped no native library from '{pluginRoot}'. '{root}' contains none " +
                $"of {nameof(SteamPluginCatalog)}'s native plugins under it, so the player will throw " +
                "DllNotFoundException the moment it touches that SDK. Check that the build's " +
                $"profile defines BH_BUILD_STEAM and that {nameof(SteamPluginGate)} is registered.");
        }

        private static void Strip(List<string> found, string root, HashSet<string> names,
            GameDistributionChannel channel)
        {
            if (found.Count == 0) return; // The gate did its job, which is the ordinary outcome.

            Debug.LogWarning(
                $"[Build] A {channel} build was written carrying {found.Count} Steam native " +
                $"file(s) - {nameof(SteamPluginGate)} did not cover them. Removing: {Describe(found, root)}");

            foreach (var path in found) Remove(path);

            var remaining = Find(root, names);
            if (remaining.Count == 0) return;

            throw new BuildFailedException(
                $"A {channel} build still contains Steam native libraries that could not be removed: " +
                $"{Describe(remaining, root)}. The player ships another store's binaries.");
        }

        // A whole-tree walk rather than the two folders a standalone player is known to use: the
        // layout is Unity's and it has moved before, and a sweep that looked in the wrong place would
        // report a clean build while the file sat one folder over.

        /// <summary> Every entry under <paramref name="root"/> whose file name is one of
        /// <paramref name="names"/>. Directories match too - a macOS plugin bundle is one. </summary>
        public static List<string> Find(string root, HashSet<string> names)
        {
            var found = new List<string>();
            if (string.IsNullOrEmpty(root) || names == null || names.Count == 0) return found;
            if (!Directory.Exists(root)) return found;

            foreach (var path in Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories))
                if (names.Contains(Path.GetFileName(path)))
                    found.Add(path);

            return found;
        }

        /// <summary> Deletes one entry, file or directory. </summary>
        public static void Remove(string path)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
                else if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // Swallowed on purpose: the re-scan below is what decides, and it reports every
                // survivor at once rather than one exception per locked file.
                Debug.LogWarning($"[Build] Could not remove '{path}': {exception.Message}");
            }
        }

        private static string Describe(List<string> paths, string root)
        {
            var text = new StringBuilder();
            foreach (var path in paths)
            {
                if (text.Length > 0) text.Append(", ");
                text.Append(Relative(path, root));
            }

            return text.ToString();
        }

        private static string Relative(string path, string root)
            => path.Length > root.Length && path.StartsWith(root, StringComparison.Ordinal)
                ? path.Substring(root.Length + 1)
                : path;
    }
}