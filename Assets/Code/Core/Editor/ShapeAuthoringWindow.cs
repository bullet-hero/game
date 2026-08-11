#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BH.Core.Models.Scriptables;
using BH.Core.Models.States;
using BH.Core.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Utils;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace BH.Core.Editor
{
    // Adding one shape used to be six manual steps across five files: draw it in TestCollision.unity,
    // paste the triangle list into a new asset, type _colliderIndex, press "Set Guid From Index",
    // append the asset to GameResources, paint the atlas cell, then hand-add two SDK constants.
    // Nothing validated any of it, and every step is silent when it goes wrong - a preset registered
    // out of order still compiles, still loads, and simply draws the wrong shape.
    //
    // What actually holds the system together is ONE chain, and this window exists to make it
    // impossible to break by hand:
    //
    //     array slot i  ->  asset "{i+1}_Name"  ->  _colliderIndex i+1  ->  ColliderId.FromIntAtEnd(i+1)
    //                   ->  atlas cell i        ->  TextureResourceId(MinGameDefinedValue + i)
    //
    // The off-by-one is real and deliberate: the atlas is 0-based because it is a grid, the collider
    // ids are 1-based because 0 is reserved for Null. Anything that mixes the two draws shape N with
    // shape N+1's collision, which looks like a physics bug and is not one.
    //
    // The window deliberately does NOT edit the SDK submodule - it prints the two constants for the
    // author to paste (Rule 4: the SDK is its own repo). It also does not re-measure atlas coverage;
    // that is the baker's own acceptance check and duplicating the measurement would mean two
    // answers to one question. Bake from here and read the report it logs.

    /// <summary> Authoring front-end for the built-in shape presets: audit, create, register, bake. </summary>
    public class ShapeAuthoringWindow : EditorWindow
    {
        private const string MenuPath = "Game/Shapes/Shape Authoring";
        private const string PresetsFolder = "Assets/Settings/PresetsShapeColliders";

        private GameResources _gameResources;
        private ShapeMeshLibraryScriptable _library;

        private Vector2 _auditScroll;
        private Vector2 _importScroll;
        private string _newShapeName = "NewShape";
        private string _trianglesInput = string.Empty;
        private string _lastMessage = string.Empty;
        private MessageType _lastMessageType = MessageType.None;

        private readonly List<SlotReport> _report = new();
        private bool _reportBuilt;

        [MenuItem(MenuPath)]
        private static void Open() => GetWindow<ShapeAuthoringWindow>("Shape Authoring");

        private void OnEnable()
        {
            _gameResources = LoadSingle<GameResources>();
            _library = _gameResources != null ? _gameResources.ShapeMeshes : LoadSingle<ShapeMeshLibraryScriptable>();
        }

        private void OnGUI()
        {
            DrawTargets();
            if (_gameResources == null)
            {
                EditorGUILayout.HelpBox($"No {nameof(GameResources)} assigned - nothing to audit against.",
                    MessageType.Warning);
                return;
            }

            EditorGUILayout.Space();
            DrawAudit();
            EditorGUILayout.Space();
            DrawCreate();
            EditorGUILayout.Space();
            DrawBake();

            if (_lastMessageType != MessageType.None)
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox(_lastMessage, _lastMessageType);
            }
        }

        // ==================== targets ====================

        private void DrawTargets()
        {
            EditorGUILayout.LabelField("Targets", EditorStyles.boldLabel);
            using (var check = new EditorGUI.ChangeCheckScope())
            {
                _gameResources = (GameResources)EditorGUILayout.ObjectField(nameof(GameResources),
                    _gameResources, typeof(GameResources), false);
                _library = (ShapeMeshLibraryScriptable)EditorGUILayout.ObjectField("Mesh Library",
                    _library, typeof(ShapeMeshLibraryScriptable), false);
                if (check.changed) _reportBuilt = false;
            }
        }

        // ==================== audit ====================

        private readonly struct SlotReport
        {
            public readonly int Slot;
            public readonly string AssetName;
            public readonly int Triangles;
            public readonly int Vertices;
            public readonly int BackFacing;
            public readonly string Problem;

            public SlotReport(int slot, string assetName, int triangles, int vertices, int backFacing, string problem)
            {
                Slot = slot;
                AssetName = assetName;
                Triangles = triangles;
                Vertices = vertices;
                BackFacing = backFacing;
                Problem = problem;
            }

            public bool IsBroken => !string.IsNullOrEmpty(Problem);
        }

        private void DrawAudit()
        {
            EditorGUILayout.LabelField("Audit", EditorStyles.boldLabel);

            if (!_reportBuilt && GUILayout.Button("Run audit", GUILayout.Height(24f))) BuildReport();
            if (!_reportBuilt) return;

            var broken = 0;
            foreach (var slot in _report)
            {
                if (slot.IsBroken) broken++;
            }

            EditorGUILayout.HelpBox(broken == 0
                    ? $"{_report.Count} slots, every one consistent with its atlas cell and ColliderId."
                    : $"{broken} of {_report.Count} slots have a problem - listed below.",
                broken == 0 ? MessageType.Info : MessageType.Error);

            using (var scroll = new EditorGUILayout.ScrollViewScope(_auditScroll, GUILayout.Height(220f)))
            {
                _auditScroll = scroll.scrollPosition;
                foreach (var slot in _report)
                {
                    if (!slot.IsBroken) continue;
                    EditorGUILayout.LabelField($"[{slot.Slot}] {slot.AssetName}", slot.Problem);
                }
                if (broken == 0) EditorGUILayout.LabelField("Nothing to report.");
            }

            if (GUILayout.Button("Re-run audit")) BuildReport();
        }

        private void BuildReport()
        {
            _report.Clear();
            _reportBuilt = true;

            var shapes = _gameResources.CompositeShapes;
            var seenIds = new Dictionary<ColliderId, int>();

            // TexturePresetsCount is what the render path iterates, the array is what the editor
            // registers into. They are two numbers describing one thing, so they disagree silently.
            if (shapes.Count != _gameResources.TexturePresetsCount)
            {
                _report.Add(new SlotReport(-1, "(counts)", 0, 0, 0,
                    $"CompositeShapes holds {shapes.Count} presets but TexturePresetsCount is " +
                    $"{_gameResources.TexturePresetsCount} - the tail of whichever is longer is never used."));
            }

            for (var slot = 0; slot < shapes.Count; slot++)
            {
                var shape = shapes[slot];
                if (shape == null)
                {
                    _report.Add(new SlotReport(slot, "(missing)", 0, 0, 0, "empty array element"));
                    continue;
                }

                var problems = new StringBuilder();

                var expectedId = new ColliderId(GuidHelper.FromIntAtEnd(slot + 1));
                if (!shape.ColliderId.Equals(expectedId))
                {
                    problems.Append($"ColliderId is {shape.ColliderId} but slot {slot} must be {expectedId} " +
                                    "(press Set Guid From Index on the asset); ");
                }

                if (seenIds.TryGetValue(shape.ColliderId, out var firstSlot))
                    problems.Append($"same ColliderId as slot {firstSlot}; ");
                else
                    seenIds.Add(shape.ColliderId, slot);

                var expectedPrefix = (slot + 1).ToString(CultureInfo.InvariantCulture) + "_";
                if (!shape.name.StartsWith(expectedPrefix, StringComparison.Ordinal))
                    problems.Append($"name should start with \"{expectedPrefix}\"; ");

                if (shape.Indices.Count == 0)
                    problems.Append("no geometry; ");
                else if (shape.Indices.Count % 3 != 0)
                    problems.Append($"{shape.Indices.Count} indices is not a whole number of triangles; ");

                var backFacing = ShapeMeshUtils.CountBackFacing(shape.Vertices, shape.Indices);
                if (backFacing > 0)
                    problems.Append($"{backFacing} back-facing triangle(s) - those get culled away; ");

                _report.Add(new SlotReport(slot, shape.name, shape.Indices.Count / 3,
                    shape.Vertices.Count, backFacing, problems.ToString()));
            }

            // Not a defect, but the one gap an author cannot see from the assets: a preset with no
            // named constant is only addressable by raw index from code.
            var unnamed = new StringBuilder();
            for (var slot = 0; slot < shapes.Count; slot++)
            {
                if (shapes[slot] == null) continue;
                if (slot + 1 <= NamedColliderConstants) continue;
                unnamed.Append(shapes[slot].name).Append(' ');
            }
            if (unnamed.Length > 0)
            {
                _report.Add(new SlotReport(-1, "(constants)", 0, 0, 0,
                    $"no named ColliderId/TextureResourceId constant in the SDK for: {unnamed}"));
            }
        }

        // How many of the presets the SDK actually names. Kept as a number rather than reflected out
        // of ColliderId, because the point is to notice when the two drift apart, and a reflection
        // that follows the SDK automatically would never notice anything.
        private const int NamedColliderConstants = 78;

        // ==================== create ====================

        private void DrawCreate()
        {
            EditorGUILayout.LabelField("New shape", EditorStyles.boldLabel);

            var nextSlot = _gameResources.CompositeShapes.Count;
            EditorGUILayout.LabelField("Next slot",
                $"{nextSlot}  →  asset \"{nextSlot + 1}_{_newShapeName}\", atlas cell {nextSlot}");

            _newShapeName = EditorGUILayout.TextField("Name", _newShapeName);

            EditorGUILayout.LabelField("Triangles (x1 y1 x2 y2 x3 y3 per line)");
            using (var scroll = new EditorGUILayout.ScrollViewScope(_importScroll, GUILayout.Height(90f)))
            {
                _importScroll = scroll.scrollPosition;
                _trianglesInput = EditorGUILayout.TextArea(_trianglesInput, GUILayout.ExpandHeight(true));
            }

            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_newShapeName)))
            {
                if (GUILayout.Button("Create, register and select", GUILayout.Height(26f)))
                    CreateShape(nextSlot);
            }

            if (GUILayout.Button("Copy SDK constants for next slot"))
                EditorGUIUtility.systemCopyBuffer = BuildConstants(nextSlot, _newShapeName);
        }

        private void CreateShape(int slot)
        {
            if (!TryParseTriangles(_trianglesInput, out var triangles, out var parseError))
            {
                Report(parseError, MessageType.Error);
                return;
            }

            var asset = CreateInstance<CompositeColliderShapeScriptable>();
            asset.name = $"{slot + 1}_{_newShapeName}";
            if (triangles.Count > 0) asset.SetTriangles(triangles);

            var path = AssetDatabase.GenerateUniqueAssetPath($"{PresetsFolder}/{asset.name}.asset");
            AssetDatabase.CreateAsset(asset, path);

            // _guid and _colliderIndex are private and the whole point of this window is that they
            // are never typed by hand, so they are written through SerializedObject rather than
            // through the asset's own [Button].
            var assetObject = new SerializedObject(asset);
            assetObject.FindProperty("_colliderIndex").intValue = slot + 1;
            var guidProperty = assetObject.FindProperty("_guid").FindPropertyRelative("m_SerializedGuid");
            if (guidProperty != null) guidProperty.stringValue = GuidHelper.FromIntAtEnd(slot + 1).ToString();
            assetObject.ApplyModifiedPropertiesWithoutUndo();

            // TexturePresetsCount moves with the array, or the render path iterates a range the
            // array does not cover - see BuildReport's counts check.
            var resourcesObject = new SerializedObject(_gameResources);
            var array = resourcesObject.FindProperty("_compositeShapes");
            array.InsertArrayElementAtIndex(slot);
            array.GetArrayElementAtIndex(slot).objectReferenceValue = asset;
            var countProperty = resourcesObject.FindProperty("<TexturePresetsCount>k__BackingField");
            if (countProperty != null) countProperty.intValue = slot + 1;
            resourcesObject.ApplyModifiedProperties();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
            _reportBuilt = false;

            Report($"Created '{asset.name}' at {path}, registered into {_gameResources.name} slot {slot}.\n" +
                   $"Still to do by hand: paint atlas cell {slot}, add the SDK constants below, then bake.\n\n" +
                   BuildConstants(slot, _newShapeName), MessageType.Info);
        }

        private static string BuildConstants(int slot, string shapeName)
        {
            var number = (slot + 1).ToString(CultureInfo.InvariantCulture);
            return $"// ColliderId.cs\npublic static readonly ColliderId {shapeName} = new(GuidHelper.FromIntAtEnd({number}));\n\n" +
                   $"// TextureResourceId.cs\npublic static readonly TextureResourceId {shapeName} = " +
                   $"new({nameof(TextureResourceId.MinGameDefinedValue)} + {slot});";
        }

        // Deliberately the dumbest possible format: six numbers a line, whitespace or commas. The
        // source is a scene the author drew by hand, so anything structured would mean maintaining a
        // second exporter to match it.
        private static bool TryParseTriangles(string text, out List<TriangleColliderState> triangles, out string error)
        {
            triangles = new List<TriangleColliderState>();
            error = null;
            if (string.IsNullOrWhiteSpace(text)) return true;

            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;

                var parts = line.Split(new[] { ' ', '\t', ',', ';', '(', ')' },
                    StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 6)
                {
                    error = $"line {i + 1}: expected 6 numbers, got {parts.Length}";
                    return false;
                }

                var numbers = new float[6];
                for (var n = 0; n < 6; n++)
                {
                    if (float.TryParse(parts[n], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[n])) continue;
                    error = $"line {i + 1}: '{parts[n]}' is not a number";
                    return false;
                }

                triangles.Add(new TriangleColliderState(
                    new float2(numbers[0], numbers[1]),
                    new float2(numbers[2], numbers[3]),
                    new float2(numbers[4], numbers[5])));
            }
            return true;
        }

        // ==================== bake ====================

        private void DrawBake()
        {
            EditorGUILayout.LabelField("Bake", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Baking regenerates every mesh and the per-cell opacity the Auto shader verdict " +
                "reads. Its console report is the acceptance check - \"opaque texels outside the " +
                "mesh\" must stay a rounding error, or the shape is clipping its own art.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(_library == null))
            {
                if (GUILayout.Button("Bake shape meshes", GUILayout.Height(26f)))
                {
                    ShapeMeshBaker.Bake(_library);
                    _reportBuilt = false;
                }
            }
        }

        // ==================== plumbing ====================

        private void Report(string message, MessageType type)
        {
            _lastMessage = message;
            _lastMessageType = type;
        }

        private static T LoadSingle<T>() where T : UnityEngine.Object
        {
            var guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");
            if (guids.Length == 0) return null;
            return AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }
    }
}
#endif
