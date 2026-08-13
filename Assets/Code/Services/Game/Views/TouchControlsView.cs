using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Game.Views
{
    // TODO temporary. A placeholder touch layer standing in for real mobile input - a virtual stick
    // (TouchJoystickView, this view's only child) plus one dash button. Everything it produces goes
    // through KeybindingsService's own virtual input layer, so no gameplay code knows touch exists;
    // deleting this means deleting this view, TouchJoystickView, the "touch-controls" block in
    // GameScreen.uxml, both registrations in GameScope, and the virtual layer in KeybindingsService.
    //
    // The dash callback registers with TrickleDown deliberately: a Button carries a Clickable
    // manipulator that handles PointerDown on the same element and stops propagation, so a
    // bubble-phase callback here is not guaranteed to run.

    /// <summary>
    /// Root of the on-screen phone controls: owns the dash button and hosts
    /// <see cref="TouchJoystickView"/> as its child, purely so the stick gets an
    /// initialize/dispose lifecycle.
    /// </summary>
    public class TouchControlsView : ViewParent
    {
        private readonly KeybindingsService _keybindings;
        private readonly Button _dash;

        private readonly CompositeDisposable _disposables = new(4);

        public TouchControlsView(KeybindingsService keybindings,
            TouchJoystickView joystick, VisualElement root) : base(root)
        {
            _keybindings = keybindings;
            _dash = root.Q<Button>("touch-dash");

            AddChild(joystick);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _dash.SubscribeCallback<PointerDownEvent>(_ => _keybindings.PressVirtualSpace(),
                TrickleDown.TrickleDown).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();

            _disposables.Dispose();
        }
    }
}
