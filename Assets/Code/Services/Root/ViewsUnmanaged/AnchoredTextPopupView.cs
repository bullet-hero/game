using BH.Services.Shared.Utils;
using SimpleUITK;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    // The geometry both floating text surfaces need, and neither may own alone. A hint tooltip and a
    // control tooltip differ in where their TEXT comes from - a localization key resolved through
    // HintService, or the `tooltip` the element already carries - and in nothing else: both open
    // beside a rect somebody pointed at, both have to stay on screen, and both are placed from code.
    //
    // It is a base class rather than a second copy of HintTooltipView because the placement here is
    // four separate decisions that took a round of measurement each, and a copy would lose one of
    // them the first time the other was edited:
    //
    //   - It opens at the anchor IMMEDIATELY and corrects itself on the first geometry pass. Waiting
    //     for a measured size would cost a visible frame of the popup sitting at the origin.
    //   - AnchoredPopupLayoutMath FLIPS it at a screen edge rather than sliding it back inside, so a
    //     popup opened from a control in the bottom-right corner never lands under the cursor.
    //   - The anchor is the SNAPSHOT the caller took, never re-derived. The editor keeps running
    //     under an open popup (the level plays, the camera moves, timelines scroll), so asking
    //     "where is that control now" would place the text somewhere the author never pointed.
    //   - The shared math flips around a POINT, which is all a context menu opened at a press needs.
    //     This anchors to a RECT, so a vertical flip lands the popup's bottom edge on the anchor's
    //     bottom edge - covering the very control that was asked about. Lifting it by the anchor's
    //     own height is the difference, and it belongs here rather than in the math: only a caller
    //     with a rect has anything to be clear of.

    /// <summary> A floating text surface placed beside the rect that asked for it. </summary>
    // IInitializable because RegisterViewUnmanaged does not register a view AS a View - nothing runs
    // InitializeImpl otherwise, and here that would silently cost the flip-at-the-edge correction,
    // since the geometry callback is registered there.
    public abstract class AnchoredTextPopupView : View, IInitializable
    {
        private readonly VisualElement _popup;
        private readonly Label _text;

        private Rect _anchorPanelRect;
        private bool _pendingPlacement;

        protected AnchoredTextPopupView(VisualElement root, string popupName, string textName)
            : base(root)
        {
            _popup = Root.Q<VisualElement>(popupName);
            _text = Root.Q<Label>(textName);

            // Hints are rich text and tooltips may be, and enableRichText cannot be set from USS.
            _text.enableRichText = true;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _popup.RegisterCallback<GeometryChangedEvent>(OnPopupGeometryChanged);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _popup.UnregisterCallback<GeometryChangedEvent>(OnPopupGeometryChanged);
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _pendingPlacement = false;
            _text.text = string.Empty;
        }

        /// <summary> The rect the open popup and its anchor occupy, in panel space. </summary>
        public bool ContainsPanelPoint(Vector2 panelPoint)
        {
            if (!IsVisible) return false;
            return _anchorPanelRect.Contains(panelPoint) || _popup.worldBound.Contains(panelPoint);
        }

        /// <summary> Shows <paramref name="text"/> beside <paramref name="anchorPanelRect"/>. </summary>
        protected void OpenText(string text, Rect anchorPanelRect)
        {
            _anchorPanelRect = anchorPanelRect;
            _text.text = text;

            // Below the anchor and left-aligned with it, which is where text reads as belonging to
            // the control above it. The flip below turns this into "above it" near the bottom edge,
            // without this having to know about edges at all.
            var anchor = new Vector2(anchorPanelRect.xMin, anchorPanelRect.yMax);
            var local = Root.WorldToLocal(anchor);
            _popup.style.left = local.x;
            _popup.style.top = local.y;

            _pendingPlacement = true;
            Show();
        }

        private void OnPopupGeometryChanged(GeometryChangedEvent evt)
        {
            if (!_pendingPlacement) return;
            _pendingPlacement = false;

            var anchor = Root.WorldToLocal(new Vector2(_anchorPanelRect.xMin, _anchorPanelRect.yMax));
            var placed = AnchoredPopupLayoutMath.Resolve(
                new float2(anchor.x, anchor.y),
                new float2(_popup.resolvedStyle.width, _popup.resolvedStyle.height),
                new float2(Root.resolvedStyle.width, Root.resolvedStyle.height));

            var flippedVertically = placed.y < anchor.y;
            if (flippedVertically) placed.y -= _anchorPanelRect.height;

            _popup.style.left = placed.x;
            _popup.style.top = math.max(placed.y, 0f);
        }
    }
}
