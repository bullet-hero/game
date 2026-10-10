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
    // The second half of the Steam plugin gate: checks the finished output against what SteamPluginGate
    // promised, both directions; presence is "at least one" native. On macOS it must run before any
    // external signing. Docs/Architecture/BUILD_SPECIFICATIONS.md, "The Steam plugin gate"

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