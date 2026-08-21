using BH.Services.Root.Services;
using BH.Services.Shared.Utils;
using SimpleUITK;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    // The short half of the hint system: one paragraph, placed beside the `?` that asked for it.
    // Everything structural here is borrowed from ContextMenuView, because the problem is the same
    // one - a floating element whose size is unknown until it has been laid out:
    //
    //   - It opens at the anchor immediately and CORRECTS itself on the first geometry pass. Waiting
    //     for a measured size would cost a visible frame of the tooltip sitting at the origin.
    //   - AnchoredPopupLayoutMath FLIPS it at a screen edge rather than sliding it back inside, so a
    //     hint opened from a button in the bottom-right corner never lands under the cursor.
    //   - The anchor is the SNAPSHOT the button took, never re-derived. The editor keeps running
    //     under an open hint (the level plays, the camera moves, timelines scroll), so asking "where
    //     is that button now" would place the tooltip somewhere the author never pointed.
    //
    // It anchors to the BUTTON'S RECT, not to a cursor position, and that is the one thing it does
    // differently from the context menu: a tooltip belongs to a control, and it must land in the
    // same place whether it was opened by a click or by a mouse resting on it, where there is no
    // press position to speak of.
    //
    // Dismissal is not this view's job - HintRouter owns it, because the tooltip's own backdrop
    // deliberately does not pick. See the comment in HintTooltip.uxml.

    /// <summary> Floating, text-only hint placed beside the button that asked for it. </summary>
    // IInitializable for the reason spelled out on HintWindowView: without it InitializeImpl never
    // runs, and here that would silently cost the flip-at-the-edge correction, since the geometry
    // callback is registered there.
    public class HintTooltipView : View, IInitializable
    {
        private readonly HintService _hints;

        private readonly VisualElement _tooltip;
        private readonly Label _text;

        private Rect _anchorPanelRect;
        private bool _pendingPlacement;

        public HintTooltipView(VisualElement root, HintService hints) : base(root)
        {
            _hints = hints;

            _tooltip = Root.Q<VisualElement>("hint-tooltip");
            _text = Root.Q<Label>("hint-tooltip-text");

            // Every hint is rich text, and enableRichText cannot be set from USS.
            _text.enableRichText = true;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _tooltip.RegisterCallback<GeometryChangedEvent>(OnTooltipGeometryChanged);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _tooltip.UnregisterCallback<GeometryChangedEvent>(OnTooltipGeometryChanged);
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _pendingPlacement = false;
            _text.text = string.Empty;
        }

        /// <summary> The rect the open tooltip and its button occupy, in panel space. </summary>
        public bool ContainsPanelPoint(Vector2 panelPoint)
        {
            if (!IsVisible) return false;
            return _anchorPanelRect.Contains(panelPoint) || _tooltip.worldBound.Contains(panelPoint);
        }

        /// <summary> Resolves <paramref name="key"/> and shows it beside <paramref name="anchorPanelRect"/>. </summary>
        public void Open(string key, Rect anchorPanelRect)
        {
            _anchorPanelRect = anchorPanelRect;

            // Shown rather than swallowed, same call HintWindowView makes: an empty tooltip says
            // nothing about which hint is missing. HintService has already warned, once.
            _text.text = _hints.TryResolveTooltip(key, out var body) ? body : $"Missing hint: {key}";

            // Below the button and left-aligned with it, which is where a hint reads as belonging to
            // the control above it. The flip in AnchoredPopupLayoutMath turns this into "above it"
            // near the bottom edge, without this having to know about edges at all.
            var anchor = new Vector2(anchorPanelRect.xMin, anchorPanelRect.yMax);
            var local = Root.WorldToLocal(anchor);
            _tooltip.style.left = local.x;
            _tooltip.style.top = local.y;

            _pendingPlacement = true;
            Show();
        }

        private void OnTooltipGeometryChanged(GeometryChangedEvent evt)
        {
            if (!_pendingPlacement) return;
            _pendingPlacement = false;

            var anchor = Root.WorldToLocal(new Vector2(_anchorPanelRect.xMin, _anchorPanelRect.yMax));
            var placed = AnchoredPopupLayoutMath.Resolve(
                new float2(anchor.x, anchor.y),
                new float2(_tooltip.resolvedStyle.width, _tooltip.resolvedStyle.height),
                new float2(Root.resolvedStyle.width, Root.resolvedStyle.height));

            // The shared math flips around a POINT, which is all a context menu opened at a press
            // ever needs. A tooltip is anchored to a RECT, so a vertical flip lands its bottom edge
            // on the button's bottom edge - covering the very button that was asked about. Lifting
            // it by the button's own height is the whole difference, and it belongs here rather than
            // in the math: only this caller has a rect to be clear of.
            var flippedVertically = placed.y < anchor.y;
            if (flippedVertically) placed.y -= _anchorPanelRect.height;

            _tooltip.style.left = placed.x;
            _tooltip.style.top = math.max(placed.y, 0f);
        }
    }
}
