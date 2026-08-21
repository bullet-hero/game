using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // How a `?` reaches the one service that answers it. A BUBBLING event rather than the service
    // querying the tree for hint buttons, and the reason is what the editor's tree is made of: Raw
    // rows behind ListView.makeItem, RawAddView regenerating its fields per opening, every
    // UXML/Utils/*Item.uxml row, the timeline drawers' pools, ContextMenuView renting Buttons, and
    // every search cell. A one-shot root.Query<...>() at Initialize sees none of them, and
    // re-querying per rebind pushes hint wiring into every view's bind path - which is the "one
    // menu versus five menus that drift apart" failure ContextMenuView's own header argues against,
    // and would re-register handlers on recycled elements besides.
    //
    // A button registers one handler on ITSELF in its own constructor and therefore works the
    // instant it exists, cloned or pooled or neither. The event then bubbles to the panel root,
    // where a single registration covers every screen and every modal at once, because they are all
    // siblings under that root.
    //
    // THE ANCHOR IS A SNAPSHOT, and that is a correctness rule rather than an optimisation - the
    // same one ContextMenuAnchor documents. The editor keeps running under an open hint: the level
    // plays, so the camera moves, and a timeline scrolls. Re-deriving "where is that button" when
    // the text finally resolves would place the tooltip somewhere the author never pointed.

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
