#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BH.Core.Models.Scriptables;
using BH.Core.Utils;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace BH.Core.Editor
{
    // Regenerates a ShapeMeshLibraryScriptable from GameResources: one render mesh per collider
    // preset, plus the per-cell texture opacity the Auto shader verdict reads. Driven from the
    // library's own inspector, which hands its own instance in - there is deliberately no asset
    // search for the target, so baking always writes into the asset the author is looking at rather
    // than into whichever one FindAssets happened to return first.
    //
    // The coverage report at the end is the acceptance check for the whole bake, not decoration. A
    // mesh that misses part of its own atlas cell clips authored art, and the project's decision to
    // accept aliased opaque edges does not cover a shape missing a limb - so the number to watch is
    // "opaque texels outside the mesh", and it should be a rounding error rather than a percentage.

    public static class ShapeMeshBaker
    {
        public static void Bake(ShapeMeshLibraryScriptable library)
        {
            if (library == null)
            {
                Debug.LogError($"[{nameof(ShapeMeshBaker)}] No library to bake into.");
                return;
            }

            var gameResources = LoadSingle<GameResources>();
            if (gameResources == null)
            {
                Debug.LogError($"[{nameof(ShapeMeshBaker)}] No {nameof(GameResources)} asset found.");
                return;
            }

            var shapes = gameResources.CompositeShapes;
            var atlas = gameResources.TexturePresetsAtlas;
            var count = gameResources.TexturePresetsCount;

            var meshes = new Mesh[count];
            var opaque = new bool[count];
            var report = new StringBuilder();
            var backFacingTotal = 0;
            var min = new float2(float.MaxValue);
            var max = new float2(float.MinValue);

            using (var readable = new ReadableTexture(atlas))
            {
                for (var index = 0; index < count; index++)
                {
                    var shape = index < shapes.Count ? shapes[index] : null;
                    if (shape == null)
                    {
                        report.AppendLine($"{index,3}: MISSING collider preset");
                        continue;
                    }

                    var mesh = ShapeMeshUtils.CreateMesh(shape.Vertices, shape.Indices, $"Shape_{index}");
                    meshes[index] = mesh;

                    var bounds = mesh.bounds;
                    min = math.min(min, new float2(bounds.min.x, bounds.min.y));
                    max = math.max(max, new float2(bounds.max.x, bounds.max.y));

                    var uv = gameResources.CalculateAtlasUV(index);
                    var coverage = MeasureCell(readable.Texture, uv, shape);
                    opaque[index] = coverage.FullyOpaque;

                    // Should always be zero: both paths into the asset normalize winding. A non-zero
                    // number here means a preset was written by something that does not, and the
                    // symptom is a shape rendering with holes where the culled triangles were - which
                    // reads as broken geometry rather than as a winding problem.
                    var backFacing = ShapeMeshUtils.CountBackFacing(shape.Vertices, shape.Indices);
                    if (backFacing > 0) backFacingTotal += backFacing;

                    if (coverage.OpaqueOutsideMesh > 0 || !coverage.FullyOpaque || backFacing > 0)
                    {
                        report.AppendLine($"{index,3} {shape.name,-24} tris:{shape.Indices.Count / 3,3} " +
                                          $"verts:{shape.Vertices.Count,3} " +
                                          $"outside:{coverage.OpaqueOutsideMesh} " +
                                          $"opaque:{coverage.FullyOpaque} " +
                                          $"backfacing:{backFacing}");
                    }
                }
            }

            WriteSubAssets(library, meshes);
            library.SetBaked(meshes, opaque,
                new Bounds(new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, 0f),
                    new Vector3(max.x - min.x, max.y - min.y, 0.1f)));

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var summary = $"[{nameof(ShapeMeshBaker)}] Baked {meshes.Count(mesh => mesh != null)}/{count} meshes " +
                          $"into '{library.name}'.\n" +
                          (report.Length == 0 ? "Every shape covers its cell and is fully opaque." : report.ToString());

            // An error rather than a warning: a back-facing triangle is not a quality trade-off like
            // an aliased edge, it is geometry that will not be drawn at all.
            if (backFacingTotal > 0)
                Debug.LogError($"{summary}\n{backFacingTotal} back-facing triangle(s) - those get culled away.");
            else
                Debug.Log(summary);
        }

        private readonly struct CellCoverage
        {
            public readonly int OpaqueOutsideMesh;
            public readonly bool FullyOpaque;

            public CellCoverage(int opaqueOutsideMesh, bool fullyOpaque)
            {
                OpaqueOutsideMesh = opaqueOutsideMesh;
                FullyOpaque = fullyOpaque;
            }
        }

        private static CellCoverage MeasureCell(Texture2D atlas, float4 uv,
            CompositeShapeScriptable shape)
        {
            if (atlas == null) return new CellCoverage(0, false);

            // uv is (scaleX, scaleY, offsetX, offsetY) - the same rect _BaseMap_ST carries per
            // instance. One texel is taken off each edge because bilinear filtering samples across a
            // cell border, so a cell that fills its rect can still bleed its neighbour's transparent
            // texel into the shape's own edge.
            const int margin = 1;
            var x0 = Mathf.RoundToInt(uv.z * atlas.width) + margin;
            var y0 = Mathf.RoundToInt(uv.w * atlas.height) + margin;
            var w = Mathf.RoundToInt(uv.x * atlas.width) - margin * 2;
            var h = Mathf.RoundToInt(uv.y * atlas.height) - margin * 2;
            if (w <= 0 || h <= 0) return new CellCoverage(0, false);

            var pixels = atlas.GetPixels(x0, y0, w, h);

            // The one place normalization still runs, and only as a MEASUREMENT: the artwork is drawn
            // inside its cell while a preset's geometry is authored wherever it was authored, so
            // lining the two up needs the offset even though nothing applies it to the shape any
            // more. Read the resulting coverage number as "does the art match the shape's outline",
            // not as "does the art match where the shape is drawn" - the second question belongs to
            // the object's pivot and is not answered here.
            ShapeMeshUtils.GetNormalization(shape.Vertices, out var offset, out var scale);

            var fullyOpaque = true;
            var outside = 0;
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var alpha = pixels[y * w + x].a;
                    if (alpha <= 0.5f) continue;

                    // Cell space is [0, 1]; the normalized outline lives in [-0.5, 0.5].
                    var point = new float2((x + 0.5f) / w - 0.5f, (y + 0.5f) / h - 0.5f);
                    if (!ContainsPoint(shape, offset, scale, point)) outside++;
                    if (alpha < 0.999f) fullyOpaque = false;
                }
            }
            return new CellCoverage(outside, fullyOpaque);
        }

        private static bool ContainsPoint(CompositeShapeScriptable shape,
            float2 offset, float scale, float2 point)
        {
            var vertices = shape.Vertices;
            var indices = shape.Indices;
            for (var i = 0; i + 2 < indices.Count; i += 3)
            {
                var a = (vertices[indices[i]] + offset) * scale;
                var b = (vertices[indices[i + 1]] + offset) * scale;
                var c = (vertices[indices[i + 2]] + offset) * scale;

                // A zero-area triangle (duplicated or collinear vertices) contains nothing. Without
                // this the sign test below answers "inside" for it - every edge test degenerates to
                // zero, which is neither negative nor positive - and the coverage report, which is
                // this bake's whole acceptance check, would call a clipped shape fully covered.
                if (ShapeMeshUtils.SignedDoubleArea(a, b, c) == 0f) continue;

                var d1 = ShapeMeshUtils.SignedDoubleArea(point, a, b);
                var d2 = ShapeMeshUtils.SignedDoubleArea(point, b, c);
                var d3 = ShapeMeshUtils.SignedDoubleArea(point, c, a);

                var hasNegative = d1 < 0f || d2 < 0f || d3 < 0f;
                var hasPositive = d1 > 0f || d2 > 0f || d3 > 0f;
                if (!(hasNegative && hasPositive)) return true;
            }
            return false;
        }

        private static void WriteSubAssets(ShapeMeshLibraryScriptable library, IReadOnlyList<Mesh> meshes)
        {
            var path = AssetDatabase.GetAssetPath(library);
            foreach (var existing in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (existing is Mesh mesh) Object.DestroyImmediate(mesh, true);
            }
            foreach (var mesh in meshes)
            {
                if (mesh != null) AssetDatabase.AddObjectToAsset(mesh, library);
            }
        }

        private static T LoadSingle<T>() where T : Object
        {
            var guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");
            if (guids.Length == 0) return null;
            return AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        // Reads the atlas through the GPU rather than off the importer. The obvious approach - flip
        // isReadable, reimport, read, flip it back - does not work here at all: the atlas is CRUNCH
        // compressed, and Texture2D.GetPixels refuses crunched textures outright no matter how
        // readable they are. Disabling crunch as well would mean two full reimports of a 2048 texture
        // per bake, and leaves the import settings wrong if anything in between throws.
        //
        // A blit sidesteps the whole question: the GPU decompresses whatever the format is while
        // drawing it, and ReadPixels brings back plain RGBA32 that GetPixels is happy with. Nothing
        // about the asset is touched, so a failed bake cannot leave the project in a worse state.

        /// <summary> A plain RGBA32 CPU-side copy of a texture, whatever its import format. </summary>
        private readonly struct ReadableTexture : System.IDisposable
        {
            public readonly Texture2D Texture;
            private readonly bool _owned;

            public ReadableTexture(Texture2D source)
            {
                if (source == null)
                {
                    Texture = null;
                    _owned = false;
                    return;
                }

                var rt = RenderTexture.GetTemporary(source.width, source.height, 0,
                    RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                var previous = RenderTexture.active;

                Graphics.Blit(source, rt);
                RenderTexture.active = rt;

                Texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, true);
                Texture.ReadPixels(new Rect(0f, 0f, source.width, source.height), 0, 0);
                Texture.Apply(false, false);

                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                _owned = true;
            }

            public void Dispose()
            {
                if (_owned && Texture != null) Object.DestroyImmediate(Texture);
            }
        }
    }
}
#endif
