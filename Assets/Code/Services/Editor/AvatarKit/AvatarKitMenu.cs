using System.Collections.Generic;
using System.IO;
using BH.SDK.Models;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Services.Skins;
using BH.SDK.Validations;
using BH.Services.Shared.Avatars;
using BH.Shared.Logging;
using UnityEditor;
using UnityEngine;

namespace BH.Services.Editor.AvatarKit
{
    // The presets are code (AvatarSkinPresets), the blob is only their packed form: edit the table, re-pack.
    // AvatarSkinPackTests fails when the table and the pack disagree.

    /// <summary> Packs the shipped avatar skin presets into the build's streaming assets. </summary>
    public static class AvatarKitMenu
    {
        /// <summary> Where the packed presets land, the build's streaming assets. </summary>
        public static string PresetsPath => Path.Combine(Application.streamingAssetsPath,
            FileNames.SkinPresetsDirectory,
            FileNames.SkinPresetsBaseName + SerializationType.Blob.ToFileExtension());

        [MenuItem("Tools/Avatar Kit/Pack Presets")]
        public static void PackPresets()
        {
            var pack = BuildPack(out var refused);
            var serialization = new SerializationService();

            Directory.CreateDirectory(Path.GetDirectoryName(PresetsPath)!);
            File.WriteAllBytes(PresetsPath, serialization.SerializeEnvelope(pack, SerializationType.Blob));
            AssetDatabase.Refresh();

            var report = $"Avatar kit: packed {pack.Skins.Count} presets into {PresetsPath}";
            if (refused.Count > 0)
                BHLogger.LogWarning(report + $"; refused: {string.Join(", ", refused)}", null, nameof(AvatarKitMenu));
            else BHLogger.Log(report, null, nameof(AvatarKitMenu));
        }

        /// <summary> The classic skin, then every valid preset of <see cref="AvatarSkinPresets"/>. </summary>
        public static AvatarSkinPack BuildPack(out List<string> refused)
        {
            var pack = new AvatarSkinPack();
            pack.Skins.Add(AvatarSkinBuiltins.Classic);
            refused = new List<string>();

            foreach (var skin in AvatarSkinPresets.Build())
            {
                if (AvatarSkinValidation.Validate(skin).Count > 0) refused.Add(skin.Name);
                else pack.Skins.Add(skin);
            }

            return pack;
        }
    }
}