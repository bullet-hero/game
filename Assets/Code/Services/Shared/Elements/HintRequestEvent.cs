using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // A BUBBLING event, not a tree query: pooled and cloned rows (ListView, RawAddView, search cells) are
    // invisible to a one-shot Query. A button registers on ITSELF; one registration on the panel root covers
    // every screen. THE ANCHOR IS A SNAPSHOT (ContextMenuAnchor): the level runs under an open hint.

    /// <summary> Raised by a hint button when the author asks for its hint. </summary>
    public sealed class HintRequestEvent : EventBase<HintRequestEvent>
    {
        /// <summary> The full localization key the button carries. </summary>
        public string HintKey { get; private set; }

        public HintKind Kind { get; private set; }

        /// <summary> The button's own rect in panel space, taken at the moment it was asked. </summary>
        public Rect AnchorPanelRect { get; private set; }

        public static HintRequestEvent GetPooled(IHintButton source, VisualElement element)
        {
            var evt = GetPooled();
            evt.HintKey = source.HintKey;
            evt.Kind = source.Kind;
            evt.AnchorPanelRect = element.worldBound;
            evt.target = element;
            return evt;
        }

        protected override void Init()
        {
            base.Init();

            // Pooled events are reused, so every field is reset here and not only assigned above.
            bubbles = true;
            HintKey = null;
            Kind = HintKind.Tooltip;
            AnchorPanelRect = default;
        }
    }
}
