using System;
using System.Collections.Generic;
using BH.Services.Shared.UI;
using BH.Shared.Logging;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // Every inset is a MARGIN (an absolute child ignores the parent's padding), walked with a three-way
    // rule: unmarked = inset and stop, safe-area-bleed = pass through, safe-area-ignore = skip subtree.
    // Why, the floor and the width trap: Docs/Architecture/UI_LAYOUT.md

    /// <summary>
    /// Keeps every registered screen inside <see cref="Screen.safeArea"/> and at least
    /// <see cref="SafeAreaInsets.MinInset"/> off every edge, insetting the outermost unmarked element.
    /// </summary>
    public class SafeAreaService : ITickable, IDisposable
    {
        /// <summary> Marks a background: its own box reaches the edge, its children take the inset. </summary>
        public const string BleedClass = "safe-area-bleed";

        /// <summary> Marks a coordinate surface: it and its whole subtree are left alone. </summary>
        public const string IgnoreClass = "safe-area-ignore";

        // Re-applied every frame: the walk is cheap and nothing depends on catching a layout event.
        private const bool ApplyEveryFrame = true;

        // One line per screen on the first inset: "nothing moved" has look-alike causes (no cutout,
        // not laid out yet, nothing the walk would inset).
        private const bool LogFirstApply = true;

        private readonly List<Binding> _bindings = new();
        private readonly Subject<Rect> _changed = new();

        private Rect _safeArea;
        private Vector2 _screenSize;

        /// <summary> The safe area as a fraction of the screen, bottom-up like <see cref="Screen.safeArea"/>. </summary>
        public Rect NormalizedSafeArea { get; private set; } = new(0f, 0f, 1f, 1f);

        /// <summary> Fires whenever <see cref="NormalizedSafeArea"/> changes (rotation, resolution). </summary>
        public IObservable<Rect> Changed => _changed;

        /// <summary> Starts insetting the screen loaded into <paramref name="root"/>. </summary>
        public void Register(VisualElement root)
        {
            if (root == null) return;
            if (IndexOf(root) >= 0) return;

            var binding = new Binding(this, root);
            _bindings.Add(binding);

            // A baseline margin is read out of `resolvedStyle`, so the first apply waits for the panel
            // to have resolved the tree's styles - reading one before that records zeros and then
            // overwrites the authored margin with them.
            root.RegisterCallback<GeometryChangedEvent>(binding.OnGeometryChanged);

            Apply(binding);
        }

        /// <summary> Stops touching <paramref name="root"/>. Its current inline values are left as they are. </summary>
        public void Unregister(VisualElement root)
        {
            if (root == null) return;

            var index = IndexOf(root);
            if (index < 0) return;

            root.UnregisterCallback<GeometryChangedEvent>(_bindings[index].OnGeometryChanged);
            _bindings.RemoveAt(index);
        }

        /// <summary> Re-applies to every registered screen. </summary>
        public void Refresh()
        {
            foreach (var binding in _bindings)
                Apply(binding);
        }

        public void Tick()
        {
            var safeArea = Screen.safeArea;
            var screenSize = new Vector2(Screen.width, Screen.height);

            if (screenSize.x <= 0f || screenSize.y <= 0f) return;

            var changed = safeArea != _safeArea || screenSize != _screenSize;
            if (changed)
            {
                _safeArea = safeArea;
                _screenSize = screenSize;

                NormalizedSafeArea = SafeAreaInsets.Normalize(safeArea, screenSize);
                _changed.OnNext(NormalizedSafeArea);
            }

            if (changed || ApplyEveryFrame) Refresh();
        }

        public void Dispose()
        {
            foreach (var binding in _bindings)
                binding.Root?.UnregisterCallback<GeometryChangedEvent>(binding.OnGeometryChanged);

            _bindings.Clear();
            _changed.Dispose();
        }

        private int IndexOf(VisualElement root)
        {
            for (var i = 0; i < _bindings.Count; i++)
                if (_bindings[i].Root == root)
                    return i;

            return -1;
        }

        private void Apply(Binding binding)
        {
            var root = binding.Root;
            if (root?.panel == null) return;

            // The loaded root may measure zero (all children absolute); the panel's own tree has the size.
            var size = root.layout.size;
            var fallback = size.x <= 0f || size.y <= 0f;
            if (fallback) size = root.panel.visualTree?.layout.size ?? Vector2.zero;
            if (size.x <= 0f || size.y <= 0f) return;

            var screenSize = new Vector2(Screen.width, Screen.height);
            var insets = SafeAreaInsets.Resolve(Screen.safeArea, screenSize, size, SafeAreaInsets.MinInset);

            var insetCount = 0;
            var bleedCount = 0;
            Propagate(binding, root, insets, ref insetCount, ref bleedCount);

            if (LogFirstApply)
                binding.ReportFirstApply(screenSize, size, insets, fallback, insetCount, bleedCount);
        }

        // Indexed rather than `foreach (var child in container.Children())`: this runs every frame and
        // the enumerator would allocate once per container walked.
        private void Propagate(Binding binding, VisualElement container, SafeAreaInsets insets,
            ref int insetCount, ref int bleedCount)
        {
            for (var i = 0; i < container.childCount; i++)
            {
                var child = container[i];

                if (child.ClassListContains(IgnoreClass)) continue;

                if (child.ClassListContains(BleedClass))
                {
                    bleedCount++;
                    Propagate(binding, child, insets, ref insetCount, ref bleedCount);
                    continue;
                }

                ApplyMargin(binding, child, insets);
                insetCount++;
            }
        }

        private static void ApplyMargin(Binding binding, VisualElement element, SafeAreaInsets insets)
        {
            var baseline = binding.Baseline(element);

            element.style.marginLeft = baseline.Left + insets.Left;
            element.style.marginTop = baseline.Top + insets.Top;
            element.style.marginRight = baseline.Right + insets.Right;
            element.style.marginBottom = baseline.Bottom + insets.Bottom;
        }

        /// <summary> An element's authored margin, captured once, before any inset was written to it. </summary>
        private readonly struct MarginBaseline
        {
            public readonly float Left, Top, Right, Bottom;

            private MarginBaseline(VisualElement element)
            {
                var style = element.resolvedStyle;

                Left = style.marginLeft;
                Top = style.marginTop;
                Right = style.marginRight;
                Bottom = style.marginBottom;
            }

            public static MarginBaseline Capture(VisualElement element) => new(element);
        }

        /// <summary> One registered screen, plus what each element it insets looked like before we touched it. </summary>
        private sealed class Binding
        {
            public VisualElement Root { get; }

            private readonly SafeAreaService _service;
            private readonly Dictionary<VisualElement, MarginBaseline> _baselines = new();

            private bool _reported;

            public Binding(SafeAreaService service, VisualElement root)
            {
                _service = service;
                Root = root;
            }

            public void OnGeometryChanged(GeometryChangedEvent _) => _service.Apply(this);

            public MarginBaseline Baseline(VisualElement element)
            {
                if (_baselines.TryGetValue(element, out var baseline)) return baseline;

                baseline = MarginBaseline.Capture(element);
                _baselines.Add(element, baseline);

                return baseline;
            }

            /// <summary> Logs what the first real apply saw, once per screen. </summary>
            public void ReportFirstApply(Vector2 screenSize, Vector2 panelSize,
                SafeAreaInsets insets, bool usedPanelFallback, int insetCount, int bleedCount)
            {
                if (_reported) return;
                _reported = true;

                BHLogger.Log($"screen {screenSize.x}x{screenSize.y}, safe area {Screen.safeArea}, " +
                    $"panel {panelSize.x}x{panelSize.y}{(usedPanelFallback ? " (panel-tree fallback)" : "")}, " +
                    $"insets {insets}, {insetCount} inset, {bleedCount} bleed",
                    null, nameof(SafeAreaService));
            }
        }
    }
}
