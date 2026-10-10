using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // Opens the full-screen hint window (header plus scrolling body, for more than two sentences). Click
    // only: a hover that dimmed and took over the screen would be a trap. Placement rule: HintTooltipButton.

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
