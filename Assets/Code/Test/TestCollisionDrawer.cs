using System;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Scriptables;
using UnityEngine;

namespace Test
{
    // A gallery drawn by one object, not one object per shape: per-shape references went stale when the
    // library was regenerated. Library mode walks what the library holds; Single mode looks hard at one.

    public class TestCollisionDrawer : MonoBehaviour
    {
        public enum DrawMode
        {
            /// <summary> Every shape in the library, laid out in a grid. </summary>
            Library = 0,

            /// <summary> One entry, at the object's own position. </summary>
            Single = 1,
        }

        [SerializeField] private bool _renderOnSelected;
        [SerializeField] private Color _color = Color.red;
        [SerializeField] private ShapePresetLibraryScriptable _library;
        [SerializeField] private DrawMode _mode = DrawMode.Library;

        [Header("Single")]
        [SerializeField] private int _entryIndex;

        [Header("Library")]
        [SerializeField] private int _columns = 25;
        [SerializeField] private Vector2 _spacing = new(1.25f, 1.25f);

        // Zero means "everything". A cap is here because a gizmo pass runs on every Editor repaint
        // and 497 shapes is roughly 12 000 line strips - fine on a desktop, worth being able to turn
        // down while looking at something specific.
        [SerializeField] private int _maxEntries;

        [Tooltip("Editor only, and off by default - 497 labels is more text than the view can hold.")]
        [SerializeField] private bool _labels;

        private void OnDrawGizmos()
        {
            if (!_renderOnSelected) Render();
        }
        private void OnDrawGizmosSelected()
        {
            if (_renderOnSelected) Render();
        }

        private void Render()
        {
            if (_library == null || _library.Count == 0) return;

            Gizmos.color = _color;

            if (_mode == DrawMode.Single)
            {
                if (_entryIndex < 0 || _entryIndex >= _library.Count) return;

                DrawEntry(_library.Entries[_entryIndex], Vector3.zero);
                return;
            }

            var columns = Mathf.Max(1, _columns);
            var count = _maxEntries > 0 ? Mathf.Min(_maxEntries, _library.Count) : _library.Count;

            for (var i = 0; i < count; i++)
            {
                var offset = new Vector3(
                    i % columns * _spacing.x,
                    -(i / columns) * _spacing.y,
                    0f);

                DrawEntry(_library.Entries[i], offset);
            }
        }

        private void DrawEntry(ShapePresetEntry entry, Vector3 offset)
        {
            if (entry == null) return;

            ICompositeShape source = entry;
            var origin = transform.position + Vector3.Scale(offset, transform.lossyScale);

            Span<Vector3> vertices = stackalloc Vector3[3];

            foreach (var shape in source.Triangles)
            {
                vertices[0] = origin + Vector3.Scale(new Vector3(shape.point1.x, shape.point1.y), transform.lossyScale);
                vertices[1] = origin + Vector3.Scale(new Vector3(shape.point2.x, shape.point2.y), transform.lossyScale);
                vertices[2] = origin + Vector3.Scale(new Vector3(shape.point3.x, shape.point3.y), transform.lossyScale);

                Gizmos.DrawLineStrip(vertices, true);
            }

#if UNITY_EDITOR
            if (_labels)
                UnityEditor.Handles.Label(origin + Vector3.down * (0.5f * transform.lossyScale.y), entry.Name);
#endif
        }
    }
}
