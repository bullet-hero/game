using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BH.SDK.Agent;
using BH.Services.Shared.Build;
using UnityEditor;

namespace BH.Services.Editor.Build
{
    // Pure but for the file reads. Unity writes a serialized string as its int32 little-endian byte length,
    // then the bytes, so an object's name is found exactly, and "Spec_WIN" never matches "Spec_WIN_FREE".

    /// <summary> Which <see cref="BuildSpec"/> a written PC player actually carries, read from its data
    /// files: the answer when the build cache reused the root scope's scene without processing it. </summary>
    public static class BuildSpecOutputScan
    {
        // A player built with LZ4 compression packs its data into this one archive, which cannot be read here.
        private const string PackedDataName = "data.unity3d";

        /// <summary> The player's data folder, or null for a target whose data is not a plain folder
        /// (a mobile package). </summary>
        public static string DataFolder(BuildTarget target, string outputPath)
        {
            if (!AgentServerLayout.TryGetOs(target, out var os)) return null;

            var root = AgentServerLayout.PlayerRoot(os, outputPath);
            if (os == AgentOs.MacOs) return Path.Combine(root, "Contents", "Resources", "Data");
            return Path.Combine(root, Path.GetFileNameWithoutExtension(outputPath) + "_Data");
        }

        /// <summary> The names among <paramref name="specNames"/> that the data folder's files carry, sorted;
        /// null when the folder is missing or packed, so nothing can be said. </summary>
        public static List<string> Carried(string dataFolder, IEnumerable<string> specNames)
        {
            if (dataFolder == null || !Directory.Exists(dataFolder)) return null;
            if (File.Exists(Path.Combine(dataFolder, PackedDataName))) return null;

            var keys = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var name in specNames) keys[name] = Key(name);

            var found = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var file in Directory.EnumerateFiles(dataFolder))
            {
                var bytes = File.ReadAllBytes(file);
                foreach (var pair in keys)
                    if (!found.Contains(pair.Key) && bytes.AsSpan().IndexOf(pair.Value) >= 0)
                        found.Add(pair.Key);
            }

            return new List<string>(found);
        }

        /// <summary> <paramref name="name"/> as Unity serializes a string. </summary>
        public static byte[] Key(string name)
        {
            var text = Encoding.UTF8.GetBytes(name);
            var key = new byte[4 + text.Length];
            for (var i = 0; i < 4; i++) key[i] = (byte)(text.Length >> (8 * i));
            text.CopyTo(key, 4);
            return key;
        }
    }
}