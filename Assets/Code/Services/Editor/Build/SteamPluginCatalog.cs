using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;

namespace BH.Services.Editor.Build
{
    // Which plugins the gate covers, and it is a FOLDER SCAN rather than a list of file names - the
    // same reasoning `BuildSpecCatalog`'s header gives for scanning specs instead of listing them.
    // The SDK ships ten binaries across four architectures and renames them between releases; a
    // hand-kept list that stopped matching would turn BOTH halves of the gate into a no-op with no
    // error anywhere, which is the exact failure the gate exists to prevent.
    //
    // NATIVE AND MANAGED ARE BOTH GATED, but only the native ones can be VERIFIED afterwards. Under
    // IL2CPP a managed assembly has no file in the output at all - it is compiled into
    // `GameAssembly` - so "no Facepunch.Steamworks.Win64.dll in the player" is not a question the
    // finished artifact can answer. The native binaries are, they are the identifiable Steam
    // artifact a store reviewer would find, and they are the ones no scripting symbol can exclude.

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

        // BY FILE NAME, because that is the only handle a finished player gives: Unity flattens
        // `redistributable_bin/win64/steam_api64.dll` into `<Name>_Data/Plugins/x86_64/`, so the
        // asset path is gone by the time the output exists and the name is what survives the copy.
        // Two architectures of one library share a name (`libsteam_api.so`, linux32 and linux64) and
        // that is why this is a set - a build carries at most one of them and either is a hit.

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
