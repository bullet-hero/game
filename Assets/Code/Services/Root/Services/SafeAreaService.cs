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
    // EVERY INSET IS A MARGIN, and the rest of this file follows from that one decision.
    //
    // The obvious implementation - pad the panel root and let the children fall inside it - does
    // nothing here, and Unity's own documentation says why: an absolutely positioned element is offset
    // "from the respective edges of its parent", with a computed width of
    // `parent-width - left-offset - right-offset`. The parent's WIDTH, not its content box: Yoga lays
    // an absolute child out against the border box and never subtracts the parent's padding. Every
    // direct child of a screen root in this project is `position: absolute`, so a root padding is a
    // silent no-op on all of them. A margin is honoured on both kinds of child and on both edges, so
    // it is the only inset that works everywhere.
    //
    // From there the whole mechanism is one three-way decision, walked down from the root:
    //
    // - unmarked           -> inset it with a margin, and stop. Everything under it moved with it.
    // - `safe-area-bleed`  -> DON'T inset it, and apply this same rule to its children. Its own box
    //                         still reaches the physical edge, so a background or a dim overlay
    //                         painted on it covers the cutout, while its content moves in.
    // - `safe-area-ignore` -> leave it and its whole subtree alone.
    //
    // `bleed` therefore means both "I am a background" and "pass through me", which is what the
    // transparent `TemplateContainer` of each screen in a `*Root.uxml` needs: it must not be inset as
    // a block, because the opaque `bg1` container one level below it is what has to reach the edge.
    // `ignore` is for a COORDINATE SURFACE whose geometry is read back - the editor's `input-camera`,
    // or the context menu's backdrop, which places its menu with `style.left` from a pointer position.
    //
    // Neither class needs a stylesheet entry - both are read through `ClassListContains`, never
    // matched by USS - unlike the orientation classes, which do need stylesheet entries.
    //
    // One thing an INSET element must not do is size itself with `width: 100%`: a percentage resolves
    // against the parent, so the margin moves it without shrinking it and it overhangs by the inset.
    // Size such an element with `inset: 0` (or let it grow), or mark it `safe-area-bleed` and let its
    // children take the inset instead.
    //
    // Every edge is also floored at `SafeAreaInsets.MinInset`, so a screen that reports no cutout at
    // all - every desktop monitor, and the edges of a phone the notch is not on - is still held off
    // the physical edge. That is what makes this service worth ticking on PC, where `Screen.safeArea`
    // is the whole screen and the walk would otherwise write four zeros forever.

    /// <summary>
    /// Keeps every registered screen inside <see cref="Screen.safeArea"/> and at least
    /// <see cref="SafeAreaInsets.MinInset"/> off every edge, walking down from the panel root and
    /// insetting the outermost element not marked as a background or a coordinate surface.
    /// </summary>
    public class SafeAreaService : ITickable, IDisposable
    {
        /// <summary> Marks a background: its own box reaches the edge, its children take the inset. </summary>
        public const string BleedClass = "safe-area-bleed";

        /// <summary> Marks a coordinate surface: it and its whole subtree are left alone. </summary>
        public const string IgnoreClass = "safe-area-ignore";

        // Re-applying every frame instead of only when the safe area changes. The walk is cheap - it
        // descends through bleed elements only and stops at the first element it insets, so it visits
        // dozens of elements rather than the whole tree - and what it buys is that nothing depends on
        // catching a layout or rotation event at the right moment, and an element built at runtime is
        // inset the frame it appears. Turn it off and the insets are driven by `Screen` changes alone.
        private const bool ApplyEveryFrame = true;

        // One line per screen, the first time it is actually inset, carrying the numbers the whole
        // thing depends on. It is here because "nothing moved" has several causes that look identical
        // on screen - no cutout reported (a plain Game view rather than the Device Simulator), a panel
        // that has not been laid out yet, or no element the walk was willing to inset - and the line
        // says which one it is.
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

            // The element a `PanelRenderer` hands back is the one the tree was loaded INTO, which is
            // not guaranteed to be the one carrying the panel's size - a container whose children are
            // all absolutely positioned measures zero. The panel's own visual tree always has the
            // panel's dimensions, so it is what the fractions are multiplied by when the loaded root
            // has not been laid out.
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
