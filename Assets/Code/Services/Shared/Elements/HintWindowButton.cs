using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // The `?` that opens the full-screen hint window - a header plus a scrolling body, for the
    // things that need more than two sentences: spans and anchors, the seed tiers, the beat grid,
    // the timeline tools, Raw, Rules, Prefab Mode, the generators.
    //
    // Click only, with no hover gesture. A hover that dimmed the whole screen and took it over
    // would be a trap, not an affordance - opening a modal is a decision, and a decision needs a
    // press. See HintTooltipButton's header for why these are two types and for the placement rule
    // both of them share.

    /// <summary> A `?` button that opens its hint as a full-screen window. </summary>
    [UxmlElement("HintWindowButton")]
    public partial class HintWindowButton : Button, IHintButton
    {
        public const string UssClassName = "hint-btn";
        public const string ModifierUssClassName = "hint-btn--window";

        /// <inheritdoc/>
        [UxmlAttribute("key")]
        public string HintKey { get; set; }

        /// <inheritdoc/>
        public HintKind Kind => HintKind.Window;

        public HintWindowButton()
        {
            AddToClassList(UssClassName);
            AddToClassList(ModifierUssClassName);

            clicked += Dispatch;
        }

        private void Dispatch()
        {
            using var evt = HintRequestEvent.GetPooled(this, this);
            SendEvent(evt);
        }
    }
}
