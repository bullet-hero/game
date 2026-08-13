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
    // Regenerates a ShapeMeshLibraryScriptable from GameResources: one render mesh per shape preset.
    // Driven from the library's own inspector, which hands its own instance in - there is
    // deliberately no asset search for the target, so baking always writes into the asset the author
    // is looking at rather than into whichever one FindAssets happened to return first.
    //
    // It used to also read the texture atlas back off the GPU to measure two things per cell: how
    // much authored art fell outside the mesh, and whether the cell was fully opaque (which fed the
    // Auto shader verdict). Both questions died with the built-in texture presets - the game ships no
    // atlas any more, so a shape's own geometry is the only thing to bake, and the only acceptance
    // check left is winding.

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
            var count = shapes.Count;

            var meshes = new Mesh[count];
            var report = new StringBuilder();
            var backFacingTotal = 0;
            var min = new float2(float.MaxValue);
            var max = new float2(float.MinValue);

            for (var index = 0; index < count; index++)
            {
                var shape = shapes[index];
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

                // Should always be zero: both paths into the asset normalize winding. A non-zero
                // number here means a preset was written by something that does not, and the
                // symptom is a shape rendering with holes where the culled triangles were - which
                // reads as broken geometry rather than as a winding problem.
                var backFacing = ShapeMeshUtils.CountBackFacing(shape.Vertices, shape.Indices);
                if (backFacing > 0) backFacingTotal += backFacing;

                if (backFacing > 0)
                {
                    report.AppendLine($"{index,3} {shape.name,-24} tris:{shape.Indices.Count / 3,3} " +
                                      $"verts:{shape.Vertices.Count,3} " +
                                      $"backfacing:{backFacing}");
                }
            }

            WriteSubAssets(library, meshes);
            library.SetBaked(meshes,
                new Bounds(new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, 0f),
                    new Vector3(max.x - min.x, max.y - min.y, 0.1f)));

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var summary = $"[{nameof(ShapeMeshBaker)}] Baked {meshes.Count(mesh => mesh != null)}/{count} meshes " +
                          $"into '{library.name}'.\n" +
                          (report.Length == 0 ? "Every shape is wound the way the renderer expects." : report.ToString());

            // An error rather than a warning: a back-facing triangle is not a quality trade-off like
            // an aliased edge, it is geometry that will not be drawn at all.
            if (backFacingTotal > 0)
                Debug.LogError($"{summary}\n{backFacingTotal} back-facing triangle(s) - those get culled away.");
            else
                Debug.Log(summary);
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

    }
}
#endif
