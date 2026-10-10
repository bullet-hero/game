using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // A SEPARATE TYPE from HintWindowButton, not a `kind` attribute: the surface reads in the UXML tag.
    // PLACEMENT: never a CHILD of an interactive control (Button.Clickable answers descendants' pointer
    // events) - a sibling in the host's row; for a Foldout, a row that is its first child.

    /// <summary> A `?` button that opens its hint as a floating tooltip. </summary>
    [UxmlElement("HintTooltipButton")]
    public partial class HintTooltipButton : Button, IHintButton
    {
        public const string UssClassName = "hint-btn";
        public const string ModifierUssClassName = "hint-btn--tooltip";

        // A const, not a setting: the shared Settings screen has no EditorSettings asset. If it must be
        // tunable it belongs in UserSettings' GameEditorSettings, as a decision.

        /// <summary> How long a pointer must rest on the button before the tooltip opens. </summary>
        public const float HoverDelaySeconds = 0.5f;

        /// <inheritdoc/>
        [UxmlAttribute("key")]
        public string HintKey { get; set; }

        /// <inheritdoc/>
        public HintKind Kind => HintKind.Tooltip;

        public HintTooltipButton()
        {
            AddToClassList(UssClassName);
            AddToClassList(ModifierUssClassName);

            clicked += Dispatch;
            _ = new LongHoverGesture(this, HoverDelaySeconds, Dispatch);
        }

        private void Dispatch()
        {
            using var evt = HintRequestEvent.GetPooled(this, this);
            SendEvent(evt);
        }
    }
}
