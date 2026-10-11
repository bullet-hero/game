using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Root.ViewsUnmanaged
{
    // The control tooltip: the `tooltip` a button carries, drawn beside it because UI Toolkit paints none at
    // runtime (Docs/Architecture/HINTS_AND_TOOLTIPS.md). Takes resolved TEXT, unlike HintTooltipView's
    // key; TooltipRouter adds the shortcut.

    /// <summary> Floating, single-line tooltip placed beside the control it belongs to. </summary>
    public class TooltipView : AnchoredTextPopupView
    {
        public TooltipView(VisualElement root) : base(root, "tooltip", "tooltip-text")
        {
        }

        /// <summary> Shows <paramref name="text"/> beside <paramref name="anchorPanelRect"/>. </summary>
        public void Open(string text, Rect anchorPanelRect) => OpenText(text, anchorPanelRect);
    }
}
