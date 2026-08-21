using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // The `?` that opens a small text-only tooltip beside itself. It is a SEPARATE TYPE from
    // HintWindowButton rather than one element with a `kind` attribute, because the two surfaces
    // were asked for as two things that never turn into each other - and the split pays off in the
    // markup too: which surface a `?` opens is readable in the UXML tag, without reading an
    // attribute, and each type carries its own icon through its own USS class.
    //
    // PLACEMENT RULE, and it is easy to get wrong: a hint button is never a CHILD of an interactive
    // control. Button.Clickable responds to pointer events on its descendants, so a `?` dropped
    // inside a Toggle or inside the editor's `multi-select-status` button fires that control
    // instead. Always a sibling in the host's row. The same goes for a Foldout, for a different
    // reason - a child of <ui:Foldout> lands in its CONTENT, not beside its arrow, so a foldout's
    // hint goes in a row that is the foldout's first child.

    /// <summary> A `?` button that opens its hint as a floating tooltip. </summary>
    [UxmlElement("HintTooltipButton")]
    public partial class HintTooltipButton : Button, IHintButton
    {
        public const string UssClassName = "hint-btn";
        public const string ModifierUssClassName = "hint-btn--tooltip";

        // A const rather than a serialized setting: the same button appears on the shared Settings
        // screen, which has no EditorSettings asset to read, and this is no single screen's number.
        // If it ever has to be tunable it belongs in UserSettings' GameEditorSettings, which is a
        // deliberate decision rather than a default.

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
