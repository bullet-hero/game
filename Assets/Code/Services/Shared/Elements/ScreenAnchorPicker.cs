using System;
using BH.SDK.Models.Enums.Controls;
using BH.Services.Shared.Controls;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // The phone drawn with the stick and dash where they will be; a tap on a ninth moves the selected one. It
    // draws the layout AFTER handedness (OnScreenLayout.Mirror) and mirrors a tap back, so the stored anchor
    // stays right-handed (Mirror is its own inverse). Owns no value: it reports (control, anchor).

    /// <summary> Which on-screen control a pick moves. </summary>
    public enum ScreenAnchorTarget
    {
        Joystick,
        Dash,
    }

    /// <summary> A phone-shaped 3x3 picker for the touch stick's and dash button's anchors. </summary>
    [UxmlElement("ScreenAnchorPicker")]
    public partial class ScreenAnchorPicker : VisualElement
    {
        public const string UssClassName = "anchor-picker";
        public const string ScreenUssClassName = "anchor-picker__screen";
        public const string CellUssClassName = "anchor-picker__cell";
        public const string MarkerUssClassName = "anchor-picker__marker";
        public const string JoystickUssClassName = "anchor-picker__marker--joystick";
        public const string DashUssClassName = "anchor-picker__marker--dash";

        private readonly ToggleButtonGroup _targets;
        private readonly Button[] _cells = new Button[9];
        private readonly VisualElement _joystick;
        private readonly VisualElement _dash;
        private readonly Subject<(ScreenAnchorTarget target, ScreenAnchor anchor)> _picked = new();

        private ScreenAnchorTarget _target = ScreenAnchorTarget.Joystick;
        private Handedness _handedness = Handedness.Right;

        /// <summary> A tap on a cell: the selected control and the anchor to store for it. </summary>
        public IObservable<(ScreenAnchorTarget target, ScreenAnchor anchor)> Picked => _picked;

        public ScreenAnchorPicker()
        {
            AddToClassList(UssClassName);

            _targets = new ToggleButtonGroup { allowEmptySelection = false, isMultipleSelection = false };
            _targets.AddToClassList("btngroup1");
            _targets.Add(new Button { text = "Joystick", focusable = true });
            _targets.Add(new Button { text = "Dash", focusable = true });
            _targets.value = new ToggleButtonGroupState(1UL, 2);
            _targets.RegisterValueChangedCallback(e =>
            {
                e.StopPropagation();
                _target = e.newValue[1] ? ScreenAnchorTarget.Dash : ScreenAnchorTarget.Joystick;
            });
            Add(_targets);

            var screen = new VisualElement();
            screen.AddToClassList(ScreenUssClassName);
            Add(screen);

            // Rows top to bottom, so the grid reads like the screen it stands for; the enum counts
            // from the bottom-left (ScreenAnchor), which Cell() translates.
            for (var row = 0; row < 3; row++)
            {
                var line = new VisualElement { style = { flexDirection = FlexDirection.Row, flexGrow = 1, flexBasis = 0, minHeight = 0 } };
                screen.Add(line);
                for (var column = 0; column < 3; column++)
                {
                    var anchor = (ScreenAnchor)((2 - row) * 3 + column);
                    var cell = new Button { focusable = true };
                    cell.AddToClassList(CellUssClassName);
                    cell.clicked += () => OnCell(anchor);
                    _cells[(int)anchor] = cell;
                    line.Add(cell);
                }
            }

            _joystick = Marker(JoystickUssClassName);
            _dash = Marker(DashUssClassName);
        }

        /// <summary> Captions for the two target buttons - localized by the owner. </summary>
        public void SetCaptions(string joystick, string dash)
        {
            var buttons = _targets.Query<Button>().ToList();
            if (buttons.Count < 2) return;

            buttons[0].text = joystick;
            buttons[1].text = dash;
        }

        /// <summary> Draws both controls where they will play. Anchors are the stored, right-handed ones. </summary>
        public void SetLayout(ScreenAnchor joystick, ScreenAnchor dash, Handedness handedness)
        {
            _handedness = handedness;
            Place(_joystick, OnScreenLayout.Mirror(joystick, handedness));
            Place(_dash, OnScreenLayout.Mirror(dash, handedness));
        }

        private VisualElement Marker(string modifier)
        {
            var marker = new VisualElement { pickingMode = PickingMode.Ignore };
            marker.AddToClassList(MarkerUssClassName);
            marker.AddToClassList(modifier);
            return marker;
        }

        private void Place(VisualElement marker, ScreenAnchor shown)
        {
            var cell = _cells[(int)shown];
            if (marker.parent != cell) cell.Add(marker);
        }

        private void OnCell(ScreenAnchor shown)
        {
            _picked.OnNext((_target, OnScreenLayout.Mirror(shown, _handedness)));
        }
    }
}
