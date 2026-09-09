using System.Collections.Generic;
using BH.Core.Utils;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.VFX;

namespace BH.GamePlayer.Tests
{
    // THE ARTIFACT CAN BE EMPTY WHILE THE FILE IS PERFECT, and nothing else in the project notices.
    // On 2026-09-09 every .vfx in the project - the two graphs here, the four test ones and the VFX
    // Graph package's own templates - imported with zero exposed properties and zero events, one
    // sub-asset instead of six: the importer had produced an UNCOMPILED artifact and the asset
    // database went on serving it. Nothing failed and nothing was logged at import time. At runtime
    // EffectMath.GetSupportedMask answered false for all 51 properties, EffectsProvider cached that
    // empty mask per asset, and no property - and no OnPlay event - ever reached a graph, so the
    // game drew no particles at all, in the Editor and in every build made from that Library.
    // AssetDatabase.ImportAsset(..., ForceUpdate) restored all of it, which is what makes this a
    // Library-state failure rather than a content one.
    //
    // EffectGraphCapacityTests and EffectGraphDefaultTextureTests deliberately read the .vfx as TEXT
    // - they are about what the author wrote - so neither of them can see this. This one is the
    // opposite half by construction: it asks the COMPILED asset, and it is the only test that fails
    // when the file on disk is right and what the game loads is empty.

    /// <summary> The compiled effect graphs actually expose what EffectGameStatic pushes into
    /// them - an empty import is a silent, total loss of particles. </summary>
    public class EffectGraphCompiledTests
    {
        private const string LocalGraph = "Assets/Art/VisualEffects/UniversalVFX_Local.vfx";
        private const string WorldGraph = "Assets/Art/VisualEffects/UniversalVFX_World.vfx";

        [Test]
        [TestCase(LocalGraph)]
        [TestCase(WorldGraph)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CompiledGraph_ExposesEveryPropertyTheGamePushes(string path)
        {
            var exposed = LoadExposedIds(path);

            // Asked first and separately: zero is the empty-artifact failure above, and reporting it
            // as "51 properties are missing" would read as a graph the author broke.
            Assert.That(exposed, Is.Not.Empty,
                $"'{path}' compiled to a graph with NO exposed properties. The file on disk is not " +
                "the problem - the import artifact is empty. Reimport it (right-click > Reimport, " +
                "or AssetDatabase.ImportAsset with ForceUpdate); nothing draws a particle until " +
                "that asset carries its parameters again.");

            var missing = new List<string>();
            for (var propertyIndex = 0; propertyIndex < EffectGameStatic.UserPropertyCount; propertyIndex++)
            {
                var property = EffectGameStatic.UserProperties[propertyIndex];
                if (exposed.Contains(property.ShaderID)) continue;

                missing.Add($"#{propertyIndex} ({property.PropertyType})");
            }

            Assert.That(missing, Is.Empty,
                $"'{path}' does not expose {missing.Count} of the properties EffectGameStatic " +
                $"pushes: {string.Join(", ", missing)}. A property the graph lacks is skipped at " +
                "runtime with one warning and never applied - correct the table or the graph.");
        }

        // The graph's parameter names go through Shader.PropertyToID because that is the form
        // EffectGameStatic stores and EffectMath pushes with - comparing strings here would test a
        // different mapping than the one the game uses.
        private static HashSet<int> LoadExposedIds(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(path);
            Assert.That(asset, Is.Not.Null, $"No effect graph at {path}");

            var properties = new List<VFXExposedProperty>();
            asset.GetExposedProperties(properties);

            var ids = new HashSet<int>();
            foreach (var property in properties)
                ids.Add(Shader.PropertyToID(property.name));
            return ids;
        }
    }
}
