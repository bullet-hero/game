using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Game.Views
{
    // TODO temporary, part of the on-screen phone controls (see TouchControlsView). This is a
    // fixed-origin virtual stick standing in for real touch input; what it is missing on purpose is
    // a dynamic origin (recentering under wherever the thumb lands) and an analog magnitude - the
    // latter would change nothing today, since KeybindingsService.MoveDirection normalizes, exactly
    // as it must for a keyboard.
    //
    // The output goes through KeybindingsService's virtual input layer, so no gameplay code knows
    // a stick exists. Pointer callbacks register with TrickleDown for the same reason the dash
    // button's do - see TouchControlsView.

    /// <summary>
    /// Virtual movement stick: drag anywhere inside its element to steer, release to stop.
    /// Writes straight into <see cref="KeybindingsService.VirtualMoveDirection"/>.
    /// </summary>
    public class TouchJoystickView : View
    {
        // TODO temporary tuning constants. These belong on a settings asset (GameSettings, or a
        // touch-specific one) the moment this stops being a placeholder - a player has to be able
        // to resize a thumb control, and a const cannot be tuned per device.

        /// <summary> How far the knob's centre travels from the stick's centre, in reference px. </summary>
        private const float MaxTravelPixels = 100f;
        /// <summary> Output below this fraction of full travel reads as "not moving". </summary>
        private const float DeadZone = 0.18f;

        private readonly KeybindingsService _keybindings;
        private readonly VisualElement _knob;

        private int _pointerId = PointerId.invalidPointerId;
        private bool IsHeld => _pointerId != PointerId.invalidPointerId;

        private readonly CompositeDisposable _disposables = new(8);

        public TouchJoystickView(KeybindingsService keybindings, VisualElement root) : base(root)
        {
            _keybindings = keybindings;
            _knob = root.Q<VisualElement>("touch-joystick-knob");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            Root.SubscribeCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown).AddTo(_disposables);
            Root.SubscribeCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown).AddTo(_disposables);
            Root.SubscribeCallback<PointerUpEvent>(evt => ReleaseIfOwned(evt.pointerId),
                TrickleDown.TrickleDown).AddTo(_disposables);
            Root.SubscribeCallback<PointerCancelEvent>(evt => ReleaseIfOwned(evt.pointerId),
                TrickleDown.TrickleDown).AddTo(_disposables);
            Root.SubscribeCallback<PointerCaptureOutEvent>(_ => Release(), TrickleDown.TrickleDown).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();

            _disposables.Dispose();
            Release();
        }

        protected override void HideImpl()
        {
            base.HideImpl();

            // Hiding mid-drag would otherwise latch the direction on forever - nothing can deliver
            // a PointerUp to a display:none element.
            Release();
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (IsHeld) return; // a second finger on the stick is ignored, not a re-grab

            _pointerId = evt.pointerId;
            Root.CapturePointer(evt.pointerId);
            Drag(evt.localPosition);
        }
        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (!IsHeld || evt.pointerId != _pointerId) return;
            Drag(evt.localPosition);
        }
        private void ReleaseIfOwned(int pointerId)
        {
            if (!IsHeld || pointerId != _pointerId) return;
            if (Root.HasPointerCapture(pointerId)) Root.ReleasePointer(pointerId);
            Release();
        }

        // Pointer positions are local to the element and grow downward; the input direction every
        // consumer expects grows upward, so only the Y flip stands between the two.
        private void Drag(Vector3 localPosition)
        {
            var offset = (Vector2)localPosition - Root.contentRect.center;
            var clamped = Vector2.ClampMagnitude(offset, MaxTravelPixels);

            _knob.style.translate = new Translate(new Length(clamped.x), new Length(clamped.y));

            var direction = new Vector2(clamped.x, -clamped.y) / MaxTravelPixels;
            _keybindings.VirtualMoveDirection = direction.magnitude < DeadZone ? Vector2.zero : direction;
        }
        private void Release()
        {
            _pointerId = PointerId.invalidPointerId;
            _knob.style.translate = new Translate(new Length(0f), new Length(0f));
            _keybindings.VirtualMoveDirection = Vector2.zero;
        }
    }
}
