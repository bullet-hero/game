using BH.Services.Root.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Root.ViewsUnmanaged
{
    // The short half of the hint system: one paragraph, placed beside the `?` that asked for it.
    // Everything about WHERE it lands is AnchoredTextPopupView's, shared with the control tooltip;
    // what stays here is the one thing that is this surface's own - a hint is addressed by KEY, and
    // the key is resolved at open time rather than cached (see HintService).
    //
    // Dismissal is not this view's job - HintRouter owns it, because the tooltip's own backdrop
    // deliberately does not pick. See the comment in HintTooltip.uxml.

    /// <summary> Floating, text-only hint placed beside the button that asked for it. </summary>
    public class HintTooltipView : AnchoredTextPopupView
    {
        private readonly HintService _hints;

        public HintTooltipView(VisualElement root, HintService hints)
            : base(root, "hint-tooltip", "hint-tooltip-text")
        {
            _hints = hints;
        }

        /// <summary> Resolves <paramref name="key"/> and shows it beside <paramref name="anchorPanelRect"/>. </summary>
        public void Open(string key, Rect anchorPanelRect)
        {
            // Shown rather than swallowed, same call HintWindowView makes: an empty tooltip says
            // nothing about which hint is missing. HintService has already warned, once.
            var body = _hints.TryResolveTooltip(key, out var resolved)
                ? resolved
                : _hints.DescribeMissing(key);
            OpenText(body, anchorPanelRect);
        }
    }
}