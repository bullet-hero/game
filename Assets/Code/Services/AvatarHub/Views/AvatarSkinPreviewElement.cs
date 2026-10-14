using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Values;
using BH.SDK.Services.Skins;
using BH.Services.Shared.Avatars;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.AvatarHub.Views
{
    // Draws the skin's own geometry, no render texture: every filled cell's part, turned and scaled into its
    // cell rect. UI Toolkit draws only clockwise triangles on screen, so each triangle is ordered here.

    /// <summary> A skin drawn flat in the UI, optionally damaged the way the body tears. </summary>
    public class AvatarSkinPreviewElement : VisualElement
    {
        /// <summary> The seed every preview tears with, so a slider always tears the same way. </summary>
        public const uint PreviewSeed = 12345u;

        private readonly List<Vector2> _positions = new();
        private readonly List<Color32> _colors = new();
        private readonly List<ushort> _indices = new();

        private AvatarSkin _skin;
        private AvatarPreviewFace? _face;
        private float _damage;
        private bool _dirty = true;

        public AvatarSkinPreviewElement()
        {
            AddToClassList("avatar-preview");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;
            RegisterCallback<GeometryChangedEvent>(_ => MarkDirtyRepaint());
        }

        /// <summary> Where the eyes and hands go, when the icon draws them; null draws the body alone.
        /// </summary>
        public AvatarPreviewFace? Face
        {
            get => _face;
            set
            {
                _face = value;
                _dirty = true;
                MarkDirtyRepaint();
            }
        }

        /// <summary> Draws the skin as it is even when it is not a wearable body - the editor's half-made one.
        /// </summary>
        public bool Unchecked { get; set; }

        /// <summary> The skin drawn; null draws nothing. </summary>
        public AvatarSkin Skin
        {
            get => _skin;
            set
            {
                _skin = value;
                _dirty = true;
                MarkDirtyRepaint();
            }
        }

        /// <summary> How much of the body is lost, 0 whole to 1 down to its last cell. </summary>
        public float Damage
        {
            get => _damage;
            set
            {
                _damage = math.saturate(value);
                _dirty = true;
                MarkDirtyRepaint();
            }
        }

        private void Rebuild()
        {
            _dirty = false;
            _positions.Clear();
            _colors.Clear();
            _indices.Clear();
            if (_skin == null) return;

            var state = Unchecked ? AvatarSkinResolver.ResolveUnchecked(_skin, null) : AvatarSkinResolver.Resolve(_skin, null);
            var columns = (int)state.columns;
            var rows = (int)state.rows;
            var filled = state.FilledCount;
            var ranks = ShatterGridMath.BuildRanks(PreviewSeed, columns, rows, state.cellParts);
            var wholeness = math.lerp(1f, ShatterGridMath.MinWholeness(filled), _damage);
            var cell = ShatterGridMath.ExactCellSize(columns, rows) * state.size;

            // The hands sit under the body and the eyes over it, as the avatar layers them.
            if (_face is { } face && state.Has(AvatarSkinElements.Hands)) AddHands(face, _skin.Hands);

            for (var i = 0; i < state.cellParts.Length; i++)
            {
                if (state.cellParts[i] == 0) continue;
                var partIndex = state.cellParts[i] - 1;
                var part = _skin.Parts[partIndex];
                var look = state.parts[partIndex];

                var geometry = AvatarSkinShapes.Geometry(_skin, part.Shape);
                if (geometry == null) continue;
                var vertices = geometry.Vertices;
                var indices = geometry.Indices;

                var body = state.colors[math.clamp(look.color, 0, state.colors.Length - 1)];
                var lit = ShatterGridMath.CellAlpha(ranks[i], wholeness, filled);
                var color = ShatterGridMath.GhostedCellColor(body, lit);
                var color32 = (Color32)new Color(color.x, color.y, color.z, color.w);

                var centre = ShatterGridMath.CellPosition(i, columns, rows) * state.size;
                var scale = cell * look.scale;
                if (look.mirror) scale.x = -scale.x;
                math.sincos(math.radians(look.rotation), out var sin, out var cos);

                var baseVertex = _positions.Count;
                if (baseVertex + vertices.Count > ushort.MaxValue) break;
                foreach (var vertex in vertices)
                {
                    var local = new float2(vertex.X, vertex.Y) * scale;
                    var turned = new float2(local.x * cos - local.y * sin, local.x * sin + local.y * cos);
                    _positions.Add(new Vector2(centre.x + turned.x, centre.y + turned.y));
                    _colors.Add(color32);
                }

                for (var t = 0; t + 2 < indices.Count; t += 3)
                {
                    _indices.Add((ushort)(baseVertex + indices[t]));
                    _indices.Add((ushort)(baseVertex + indices[t + 1]));
                    _indices.Add((ushort)(baseVertex + indices[t + 2]));
                }
            }

            if (_face is { } eyes && state.Has(AvatarSkinElements.Eyes)) AddEyes(eyes, _skin.Eyes);
        }

        private void AddEyes(AvatarPreviewFace face, Color4Value color)
        {
            var tint = (Color32)new Color(color.R, color.G, color.B, color.A);
            AddEllipse(new float2(-face.EyeCentre.x, face.EyeCentre.y), face.EyeSize, tint);
            AddEllipse(face.EyeCentre, face.EyeSize, tint);
        }

        private void AddHands(AvatarPreviewFace face, Color4Value color)
        {
            var tint = (Color32)new Color(color.R, color.G, color.B, color.A);
            AddSquare(face.HandCentre, face.HandSize, face.HandAngle, tint);
            AddSquare(new float2(-face.HandCentre.x, face.HandCentre.y), face.HandSize, -face.HandAngle, tint);
        }

        private void AddEllipse(float2 centre, float2 size, Color32 tint)
        {
            const int sides = 20;
            var first = _positions.Count;
            _positions.Add(new Vector2(centre.x, centre.y));
            _colors.Add(tint);
            for (var i = 0; i < sides; i++)
            {
                math.sincos(math.PI * 2f * i / sides, out var sin, out var cos);
                _positions.Add(new Vector2(centre.x + cos * size.x * 0.5f, centre.y + sin * size.y * 0.5f));
                _colors.Add(tint);
                _indices.Add((ushort)first);
                _indices.Add((ushort)(first + 1 + i));
                _indices.Add((ushort)(first + 1 + (i + 1) % sides));
            }
        }

        private void AddSquare(float2 centre, float size, float angle, Color32 tint)
        {
            var first = _positions.Count;
            math.sincos(angle, out var sin, out var cos);
            foreach (var corner in new[] { new float2(-0.5f, -0.5f), new float2(0.5f, -0.5f), new float2(0.5f, 0.5f), new float2(-0.5f, 0.5f) })
            {
                var local = corner * size;
                _positions.Add(new Vector2(centre.x + local.x * cos - local.y * sin, centre.y + local.x * sin + local.y * cos));
                _colors.Add(tint);
            }

            _indices.Add((ushort)first);
            _indices.Add((ushort)(first + 1));
            _indices.Add((ushort)(first + 2));
            _indices.Add((ushort)first);
            _indices.Add((ushort)(first + 2));
            _indices.Add((ushort)(first + 3));
        }

        private void OnGenerateVisualContent(MeshGenerationContext context)
        {
            if (_dirty) Rebuild();
            if (_indices.Count == 0) return;

            var rect = contentRect;
            var side = math.min(rect.width, rect.height);
            if (side <= 0f) return;
            var origin = new Vector2(rect.x + rect.width * 0.5f, rect.y + rect.height * 0.5f);
            if (_face is { } fitted) side *= fitted.Fit;

            var mesh = context.Allocate(_positions.Count, _indices.Count);
            foreach (var (position, color) in Zip())
                mesh.SetNextVertex(new Vertex
                {
                    position = new Vector3(origin.x + position.x * side, origin.y - position.y * side, Vertex.nearZ),
                    tint = color,
                });

            for (var t = 0; t + 2 < _indices.Count; t += 3)
            {
                var a = _indices[t];
                var b = _indices[t + 1];
                var c = _indices[t + 2];

                // Up stays up on screen, so a counter-clockwise triangle in body space is one on screen too.
                var pa = _positions[a];
                var pb = _positions[b];
                var pc = _positions[c];
                var cross = (pb.x - pa.x) * (pc.y - pa.y) - (pb.y - pa.y) * (pc.x - pa.x);
                mesh.SetNextIndex(a);
                mesh.SetNextIndex(cross >= 0f ? c : b);
                mesh.SetNextIndex(cross >= 0f ? b : c);
            }
        }

        private IEnumerable<(Vector2, Color32)> Zip()
        {
            for (var i = 0; i < _positions.Count; i++) yield return (_positions[i], _colors[i]);
        }
    }
}
