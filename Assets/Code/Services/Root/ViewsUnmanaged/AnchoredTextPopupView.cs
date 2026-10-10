using BH.Services.Shared.Utils;
using SimpleUITK;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    // Placement shared by both tooltips: opens at the anchor at once and corrects on the first geometry pass;
    // the anchor is the caller's SNAPSHOT (the editor keeps running under a popup). AnchoredPopupLayoutMath
    // flips around a POINT, so a vertical flip is lifted by the anchor's own height (it is a RECT).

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
