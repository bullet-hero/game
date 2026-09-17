using BH.Core.Models.Controls;
using BH.SDK.Models.Enums.Controls;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Localization;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    // Why this exists at all: the priority list deliberately keeps a row for every device, including the
    // ones this platform does not permit, because a list that silently drops "Device Gyroscope" reads as
    // the game having lost the feature. The cost of that decision is a row a player can select and tune
    // with nothing happening - so selecting one has to say so, in the place the settings for it would
    // otherwise appear.
    //
    // Permitted is the platform gate, not the runtime one: "no pad is plugged in" is a different sentence
    // and belongs to the Active-now readout, which already reports what is actually steering the avatar.

    /// <summary>
    /// The banner shown between the priority list and the device block when the selected device is not
    /// permitted on this platform.
    /// </summary>
    public class ControlsUnsupportedView : BaseControlsPanelView
    {
        private const string UnsupportedKey = "settings_controls_unsupported-note";

        private readonly Label _text;

        private ControlDevice? _selected;

        public ControlsUnsupportedView(GameData gameData, ControlService controls, ILocalizedText text,
            VisualElement root)
            : base(gameData, controls, text, root)
        {
            _text = Root.Q<Label>("controls-unsupported-text");
        }

        protected override void RegisterImpl() { }

        /// <summary> Follows the priority list's selection; null hides the banner. </summary>
        public void Bind(ControlDevice? device)
        {
            _selected = device;
            Push();
        }

        protected override void PushImpl()
        {
            var supported = !_selected.HasValue
                            || InputPlatformRules.IsPermitted(Controls.Platform, _selected.Value);

            Display(Root, !supported);
            if (supported) return;

            // Smart Format, so the two names can swap order in a language that needs them the
            // other way round - which Russian does for this sentence.
            _text.text = Text.Get(UnsupportedKey, Localized(Controls.Platform),
                Localized(_selected.Value));
        }
    }
}
