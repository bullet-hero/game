#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using BH.Core.Models.Scriptables;
using BH.Core.Utils;
using BH.SDK.Rules;
using BH.SDK.Services.Shapes;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace BH.Core.Editor.Shapes
{
    // ONE PASS PRODUCES EVERYTHING, and that is the point of the rewrite. Adding a shape used to be
    // two disconnected halves: its collider was assembled by hand in a scene through
    // Unity.U2D.Physics.PhysicsComposer and pasted into a new asset, and a separate baker then built
    // a render mesh from whatever that asset ended up holding. Nothing tied the two together, and
    // nothing checked that either one was the shape anybody meant.
    //
    // Now the geometry comes from ShapeCatalogService - engine-agnostic, tested on its own - and
    // this walks its output once, writing the entry and its mesh side by side into a single asset.
    // Both consumers therefore read the same numbers by construction rather than by convention.
    //
    // PhysicsComposer has not been thrown away; it moved to where a second opinion belongs. A test
    // rebuilds a sample of the catalogue through it and compares - the bake is expected to be right
    // on its own, and a disagreement is a test failure rather than a step in the bake.

    /// <summary> Regenerates the built-in shape library and the ShapeId constants that name it. </summary>
    public static class ShapePresetGenerator
    {
        public static void Generate(ShapeGeneratorSettingsScriptable settings)
        {
            if (settings == null)
            {
                Debug.LogError($"[{nameof(ShapePresetGenerator)}] No settings asset.");
                return;
            }

            var library = settings.Library;
            if (library == null)
            {
                Debug.LogError($"[{nameof(ShapePresetGenerator)}] " +
                               $"{nameof(ShapeGeneratorSettingsScriptable)} has no library assigned.");
                return;
            }

            var entries = new List<ShapePresetEntry>(512);
            var meshes = new List<Mesh>(512);
            var report = new StringBuilder();
            var failed = 0;
            var backFacingTotal = 0;

            var min = new float2(float.MaxValue);
            var max = new float2(float.MinValue);

            foreach (var parameters in ShapeCatalogService.EnumerateCatalog())
            {
                var name = ShapeCatalogService.GetName(parameters);
                var shape = ShapeCatalogService.Build(parameters);

                if (shape == null)
                {
                    report.AppendLine($"{name}: built nothing");
                    failed++;
                    continue;
                }

                var vertices = new List<float2>(shape.Vertices.Count);
                foreach (var vertex in shape.Vertices) vertices.Add(new float2(vertex.X, vertex.Y));
                var indices = new List<int>(shape.Indices);

                if (indices.Count / 3 > ValueRules.MaxShapeTriangles)
                {
                    report.AppendLine($"{name}: {indices.Count / 3} triangles, over the cap");
                    failed++;
                }

                // Should always be zero: ShapeGeometryUtils.Sanitize normalizes winding on the way
                // out of the catalogue. A non-zero number means geometry reached here by some other
                // route, and the symptom is a shape rendering with holes where the culled triangles
                // were - which reads as broken geometry rather than as a winding problem.
                var backFacing = ShapeMeshUtils.CountBackFacing(vertices, indices);
                if (backFacing > 0)
                {
                    backFacingTotal += backFacing;
                    report.AppendLine($"{name}: {backFacing} back-facing triangle(s)");
                }

                var mesh = ShapeMeshUtils.CreateMesh(vertices, indices, name);
                var bounds = mesh.bounds;
                min = math.min(min, new float2(bounds.min.x, bounds.min.y));
                max = math.max(max, new float2(bounds.max.x, bounds.max.y));

                var entry = new ShapePresetEntry();
                entry.SetGenerated(shape.ShapeId, name, vertices, indices, mesh);

                entries.Add(entry);
                meshes.Add(mesh);
            }

            // The meshes have to become sub-assets BEFORE the entries referencing them are stored,
            // or every reference serializes as null: an object that belongs to no asset has nothing
            // for a reference to point at.
            WriteSubAssets(library, meshes);

            library.SetGenerated(entries, new Bounds(
                new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, 0f),
                new Vector3(max.x - min.x, max.y - min.y, 0.1f)));

            if (settings.EmitShapeIds) WriteShapeIds(settings);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var summary = $"[{nameof(ShapePresetGenerator)}] Generated {entries.Count} shapes into " +
                          $"'{library.name}'.";

            if (failed > 0 || backFacingTotal > 0)
                Debug.LogError($"{summary}\n{failed} failed, {backFacingTotal} back-facing triangle(s).\n{report}");
            else
                Debug.Log(summary);
        }

        private static void WriteSubAssets(ShapePresetLibraryScriptable library, IReadOnlyList<Mesh> meshes)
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

        private static void WriteShapeIds(ShapeGeneratorSettingsScriptable settings)
        {
            var relative = settings.ShapeIdOutputPath;
            if (string.IsNullOrWhiteSpace(relative))
            {
                Debug.LogWarning($"[{nameof(ShapePresetGenerator)}] No output path for the constants file; skipped.");
                return;
            }

            var root = Directory.GetParent(Application.dataPath)?.FullName;
            var full = root == null ? relative : Path.Combine(root, relative);

            var directory = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Debug.LogError($"[{nameof(ShapePresetGenerator)}] '{relative}' points at a directory " +
                               "that does not exist; nothing written.");
                return;
            }

            var text = ShapeIdCodeEmitter.Emit();

            // Rewritten only when it changed. The file is inside a submodule, and an identical
            // rewrite still dirties it and still makes an author read a diff of nothing.
            if (File.Exists(full) && File.ReadAllText(full) == text)
            {
                Debug.Log($"[{nameof(ShapePresetGenerator)}] '{relative}' is already up to date.");
                return;
            }

            File.WriteAllText(full, text);
            Debug.Log($"[{nameof(ShapePresetGenerator)}] Wrote '{relative}'.");
        }

        /// <summary>
        /// Checks the library against the catalogue that produced it: same shapes, same ids, same
        /// names, nothing missing and nothing extra. What the old authoring window's audit did, with
        /// the one rule it could not survive - "id equals slot plus one" - replaced by decoding the
        /// id and asking whether it agrees with the entry it sits on.
        /// </summary>
        public static string Audit(ShapePresetLibraryScriptable library)
        {
            if (library == null) return "No library to audit.";

            var problems = new StringBuilder();
            var seen = new HashSet<System.Guid>();
            var expected = new Dictionary<System.Guid, string>();

            foreach (var parameters in ShapeCatalogService.EnumerateCatalog())
                expected[ShapeCatalogService.ToShapeId(parameters).value] =
                    ShapeCatalogService.GetName(parameters);

            foreach (var entry in library.Entries)
            {
                if (entry == null)
                {
                    problems.AppendLine("an empty entry");
                    continue;
                }

                var id = entry.ShapeId;
                if (!seen.Add(id.value)) problems.AppendLine($"{entry.Name}: duplicate id");

                if (!ShapeCatalogService.TryDecode(id, out var decoded))
                {
                    problems.AppendLine($"{entry.Name}: id {id.value} decodes to no shape");
                    continue;
                }

                var name = ShapeCatalogService.GetName(decoded);
                if (name != entry.Name)
                    problems.AppendLine($"{entry.Name}: id says {name}");

                if (entry.Mesh == null) problems.AppendLine($"{entry.Name}: no baked mesh");
                if (entry.Indices.Count < 3) problems.AppendLine($"{entry.Name}: no triangles");

                foreach (var vertex in entry.Vertices)
                {
                    if (vertex.x >= ValueRules.MinShapePoint - 0.001f
                        && vertex.x <= ValueRules.MaxShapePoint + 0.001f
                        && vertex.y >= ValueRules.MinShapePoint - 0.001f
                        && vertex.y <= ValueRules.MaxShapePoint + 0.001f) continue;

                    problems.AppendLine($"{entry.Name}: point {vertex} outside the box");
                    break;
                }
            }

            foreach (var pair in expected)
            {
                if (!seen.Contains(pair.Key)) problems.AppendLine($"{pair.Value}: missing from the library");
            }

            return problems.Length == 0
                ? $"{library.Count} shapes, every one consistent with the catalogue."
                : problems.ToString();
        }
    }
}
#endif
