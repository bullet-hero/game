using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BH.GamePlayer.Tests
{
    // AN ASSET THE GRAPHS DEPEND ON THAT NOTHING NAMES IN CODE. An effect with no authored texture
    // pushes nothing at all - EffectMath.GetEffectCore leaves Index_ParticleTexture out of the
    // override mask - so it renders with the GRAPH's own default for that slot, and the graph
    // multiplies that map into colour AND alpha. The default therefore has to be an opaque white
    // texture; anything else tints every colour authored on every untextured effect in the game,
    // and a missing one tints them twice over.
    //
    // It failed exactly that way once: the default pointed into Assets/Art/Sprites/UI/, that whole
    // folder was deleted in a UI icon rework, and every effect - level content and the avatar's
    // trail/dash alike - started drawing grey and half transparent while the inspector went on
    // showing the authored (1,1,1,1). Nothing was logged, by Unity or by us: a dangling object
    // reference in a .vfx reads back as null and a null texture slot is not an error.
    //
    // It reads the GUID out of the .vfx text rather than asking the compiled graph, for the reason
    // EffectGraphCapacityTests states: checking the compiled value would need GamePlayer.Tests to
    // reference Unity.VisualEffectGraph.Runtime, which it does not. The half that actually breaks
    // is the reference, and that half is in the text.

    /// <summary> Both effect graphs default their particle texture to an asset that exists and is
    /// opaque white. </summary>
    public class EffectGraphDefaultTextureTests
    {
        private const string LocalGraph = "Assets/Art/VisualEffects/UniversalVFX_Local.vfx";
        private const string WorldGraph = "Assets/Art/VisualEffects/UniversalVFX_World.vfx";

        [Test]
        [TestCase(LocalGraph)]
        [TestCase(WorldGraph)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ParticleTextureDefault_ResolvesToAnOpaqueWhiteTexture(string path)
        {
            Assert.That(File.Exists(path), Is.True, $"No effect graph at {path}");

            var guid = ReadParticleTextureGuid(path);
            var assetPath = AssetDatabase.GUIDToAssetPath(guid);

            Assert.That(assetPath, Is.Not.Empty,
                $"'{path}' defaults ParticleTexture to GUID {guid}, which no asset in the project " +
                "carries any more. Every untextured effect draws through that slot.");

            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            Assert.That(texture, Is.Not.Null,
                $"'{assetPath}' is the ParticleTexture default of '{path}' but carries no Texture2D.");

            var (minChannel, minAlpha) = ReadDarkestPixel(texture);

            Assert.That(minChannel, Is.EqualTo(1f).Within(1f / 255f),
                $"'{assetPath}' is not white - its darkest colour channel is {minChannel}. The graph " +
                "multiplies this map into every untextured effect's colour.");
            Assert.That(minAlpha, Is.EqualTo(1f).Within(1f / 255f),
                $"'{assetPath}' is not opaque - its lowest alpha is {minAlpha}. The graph multiplies " +
                "this map into every untextured effect's alpha.");
        }

        // Line-oriented like ReadCapacity next door, and for the same reason - the file is ~0.9 MB
        // and the property sheet sits near the top. The default is one JSON blob on the line after
        // the type declaration, inside the entry whose `name:` is ParticleTexture.
        private static string ReadParticleTextureGuid(string path)
        {
            const string entryKey = "  - name: ";
            const string entryName = entryKey + "ParticleTexture";
            const string guidKey = "\"guid\":\"";

            var inEntry = false;

            foreach (var line in File.ReadLines(path))
            {
                // EVERY entry closes this one, not just the next ParticleTexture-prefixed one: the
                // sheet carries ParticleTextureUV too, and without the reset a ParticleTexture entry
                // holding no reference at all would answer with some later entry's GUID.
                if (line.StartsWith(entryKey, StringComparison.Ordinal))
                {
                    inEntry = line.Equals(entryName, StringComparison.Ordinal);
                    continue;
                }

                if (!inEntry) continue;

                var guidStart = line.IndexOf(guidKey, StringComparison.Ordinal);
                if (guidStart < 0) continue;

                guidStart += guidKey.Length;
                var guidEnd = line.IndexOf('"', guidStart);

                Assert.That(guidEnd, Is.GreaterThan(guidStart),
                    $"'{path}' has a ParticleTexture default this test cannot read: '{line}'");

                return line[guidStart..guidEnd];
            }

            Assert.Fail($"'{path}' carries no ParticleTexture default with an asset reference - the " +
                        "slot is either unset or the asset's shape changed, and this test no longer " +
                        "reads what it thinks it does.");
            return null;
        }

        // The asset is imported unreadable (and should stay that way), so the pixels come back
        // through a blit rather than through GetPixels. sRGB on the temporary target, because the
        // white this is asserting is the white the shader samples.
        private static (float MinChannel, float MinAlpha) ReadDarkestPixel(Texture2D texture)
        {
            var target = RenderTexture.GetTemporary(texture.width, texture.height, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            var readback = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);

            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                readback.Apply();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }

            var minChannel = float.MaxValue;
            var minAlpha = float.MaxValue;

            foreach (var pixel in readback.GetPixels())
            {
                minChannel = Mathf.Min(minChannel, Mathf.Min(pixel.r, Mathf.Min(pixel.g, pixel.b)));
                minAlpha = Mathf.Min(minAlpha, pixel.a);
            }

            UnityEngine.Object.DestroyImmediate(readback);
            return (minChannel, minAlpha);
        }
    }
}