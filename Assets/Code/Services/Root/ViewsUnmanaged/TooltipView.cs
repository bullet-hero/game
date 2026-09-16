using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Root.ViewsUnmanaged
{
    // The control tooltip: the one line a button carries in its own `tooltip`, drawn beside it.
    //
    // IT EXISTS BECAUSE UI TOOLKIT DRAWS NOTHING AT RUNTIME. `VisualElement.tooltip` has no surface
    // in the player at all - UnityEngine.UIElements carries the property, the TooltipEvent and
    // GetTooltipRect, while everything that PAINTS one lives in UnityEditor (TooltipManager, the
    // IMGUI TooltipView window) and never ships. What an author sees in Play mode is an editor
    // window drawn over the Game view: no USS reaches it, and it knows nothing about this project's
    // panel, which renders into its own texture (OverlayUIPanelService). So the property stays as
    // the DATA channel - every `tooltip=` in markup, every LocalizedString binding on it and
    // LocalizationCoverageTests all keep working untouched - and the drawing is ours.
    //
    // This one takes TEXT rather than a key, which is the whole difference from HintTooltipView:
    // the text has already been resolved by the binding that filled `tooltip`, and TooltipRouter
    // adds the shortcut suffix on top of it.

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
