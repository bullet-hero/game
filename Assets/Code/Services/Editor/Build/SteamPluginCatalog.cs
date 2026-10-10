using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;

namespace BH.Services.Editor.Build
{
    // A FOLDER SCAN, not a file list (the SDK renames binaries between releases). Native and managed are
    // both gated, but only native can be VERIFIED: under IL2CPP a managed assembly has no output file.

    /// <summary> The Steam plugins imported into the project. </summary>
    public static class SteamPluginCatalog
    {
        /// <summary> Every plugin under <see cref="SteamPluginPolicy.PluginRoots"/>, or under
        /// <paramref name="root"/> alone when one is given, managed and native alike. Empty when the
        /// SDK is not installed, which is an ordinary state. </summary>
        public static List<PluginImporter> FindAll(string root = null)
        {
            var found = new List<PluginImporter>();
            foreach (var importer in PluginImporter.GetAllImporters())
            {
                if (importer == null) continue;
                var gated = root == null
                    ? SteamPluginPolicy.IsGated(importer.assetPath)
                    : SteamPluginPolicy.IsUnder(importer.assetPath, root);
                if (gated) found.Add(importer);
            }

            return found;
        }

        /// <summary> Every gated plugin Unity treats as native code, optionally under one root. </summary>
        public static List<PluginImporter> FindNative(string root = null)
        {
            var found = new List<PluginImporter>();
            foreach (var importer in FindAll(root))
                if (importer.isNativePlugin)
                    found.Add(importer);

            return found;
        }

        // By file name, the only handle a finished player gives (Unity flattens the path). Two architectures
        // of one library share a name, hence a set: a build carries at most one and either is a hit.

        /// <summary> The file names a gated native plugin can appear under in a built player,
        /// optionally under one root. </summary>
        public static HashSet<string> NativeFileNames(string root = null)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var importer in FindNative(root))
            {
                var name = Path.GetFileName(importer.assetPath);
                if (!string.IsNullOrEmpty(name)) names.Add(name);
            }

            return names;
        }
    }
}
