using System;
using BH.Services.Root.Utils;
using BH.Services.Root.ViewsUnmanaged;
using BH.Services.Shared;
using BH.Services.Shared.Elements;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // ONE registration on the panel root, and every control in the game that carries a `tooltip`
    // shows one - HintRouter's trick, for the property UI Toolkit fills and then never draws. No
    // view opts in, nothing is queried per rebind, and a button cloned into a pooled row at frame
    // 40000 is handled exactly like one authored in UXML, because the router never holds an element
    // for longer than the hover that produced it.
    //
    // WHY IT PICKS RATHER THAN READING evt.target. A disabled element receives no pointer events at
    // all, and disabled is precisely when a tooltip is worth most - `undo`, `redo` and `save` spend
    // most of a session greyed out, and "why can I not press this" is the question they raise.
    // panel.Pick answers for the element under the point whatever its enabled state, and the walk
    // up from there finds the first ancestor that has something to say.
    //
    // TOUCH GETS A LONG PRESS, because a finger has no hover - the same wall LongHoverGesture
    // documents from the other side, where it simply refuses to arm. An element whose hold is
    // ALREADY spoken for is left alone: LongPressGesture marks itself with
    // `tooltip-press-taken` and this stays silent for that subtree, so the hierarchy's
    // multi-select hold and the level browser's context menu keep working exactly as before. The
    // gesture always wins; the tooltip is what gives way.
    //
    // NOTHING IS CONSUMED, and no callback here is anything but passive - TrickleDown so a handler
    // further down cannot hide a press from us, and not one call to StopPropagation. A tooltip has
    // not earned the press that dismisses it, which is the same line HintRouter draws between
    // itself and a modal's backdrop.

    /// <summary> Draws the `tooltip` of whatever control the pointer is resting on. </summary>
    public class TooltipRouter : IInitializable, IDisposable
    {
        // The same rest the `?` asks for (HintTooltipButton.HoverDelaySeconds). Two help surfaces
        // that appear after different pauses read as two unrelated behaviours rather than as one
        // system, and the author moves between them constantly.
        private const float HoverDelaySeconds = HintTooltipButton.HoverDelaySeconds;

        // Longer than the editor's own holds (which are a quarter of a second) so that a hold meant
        // for a gesture on an ANCESTOR is never stolen by a tooltip on the child under the finger.
        private const float PressDelaySeconds = 0.6f;

        // A finger is never perfectly still, and this is the same threshold the press gestures use.
        private const float PressMoveThresholdPx = 12f;

        private readonly VisualElement _root;
        private readonly TooltipView _tooltip;
        private readonly TooltipShortcutRegistry _shortcuts;
        private readonly KeybindingsService _keybindings;
        private readonly UINavigationService _navigation;

        private IVisualElementScheduledItem _pending;
        private VisualElement _candidate;
        private int _pressPointerId = -1;
        private Vector2 _pressPosition;
        private IDisposable _layerDisposable;

        public TooltipRouter(ScreenPanel panel, TooltipView tooltip, TooltipShortcutRegistry shortcuts,
            KeybindingsService keybindings, UINavigationService navigation)
        {
            _root = panel.Root;
            _tooltip = tooltip;
            _shortcuts = shortcuts;
            _keybindings = keybindings;
            _navigation = navigation;
        }

        public void Initialize()
        {
            _root.RegisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            _root.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            _root.RegisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);

            // A `?` and a control tooltip are two answers to one question, so the second to be asked
            // for closes the first. The hint's own request bubbles to this same root, which is why
            // this needs no reference to HintRouter and HintRouter needs none to this.
            _root.RegisterCallback<HintRequestEvent>(OnHintRequested);

            // The one signal that covers every way a screen or a modal can be left - a tooltip
            // raised by a hover and then left behind by a pad, a shortcut or Escape would otherwise
            // stay on screen, anchored to an element that no longer exists. HintRouter's own line.
            _layerDisposable = _navigation.LayerChanged.Subscribe(_ => Dismiss());
        }

        public void Dispose()
        {
            _root.UnregisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            _root.UnregisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            _root.UnregisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);
            _root.UnregisterCallback<HintRequestEvent>(OnHintRequested);

            _layerDisposable?.Dispose();
            _layerDisposable = null;
        }

        private void OnHintRequested(HintRequestEvent evt) => Dismiss();

        // The hover half. A mouse moving over the panel re-aims the timer whenever the control under
        // it changes, and moving off a control ends both the pending tooltip and the open one.
        private void OnPointerMove(PointerMoveEvent evt)
        {
            // Fully qualified: UnityEngine has a PointerType too and this file needs both namespaces.
            // UI Toolkit's is a set of string constants, not an enum.
            if (evt.pointerType == UnityEngine.UIElements.PointerType.touch)
            {
                // A finger that travelled was dragging, not holding. The threshold is what keeps the
                // two apart at all: a finger is never perfectly still, so a zero-tolerance cancel
                // would make the hold unreachable, and no cancel would fire it mid-drag.
                if (evt.pointerId != _pressPointerId) return;
                if ((((Vector2)evt.position) - _pressPosition).sqrMagnitude
                    < PressMoveThresholdPx * PressMoveThresholdPx) return;

                _pressPointerId = -1;
                Dismiss();
                return;
            }

            var target = Resolve(evt.position);
            if (target == _candidate)
            {
                // Still on the same control: an open tooltip stays, a pending one keeps its timer.
                if (target == null) Dismiss();
                return;
            }

            Dismiss();
            if (target == null) return;

            _candidate = target;
            Arm(HoverDelaySeconds);
        }

        // The touch half, plus the dismissal every pointer shares: a press that is not a hold ends
        // whatever is open. The press still reaches whatever it landed on - closing a tooltip is not
        // an action the author has to spend a tap on.
        private void OnPointerDown(PointerDownEvent evt)
        {
            Dismiss();

            if (evt.pointerType != UnityEngine.UIElements.PointerType.touch) return;
            if (_pressPointerId >= 0) return; // a second finger is a multi-touch gesture, never a hold

            var target = Resolve(evt.position);
            if (target == null) return;

            _candidate = target;
            _pressPointerId = evt.pointerId;
            _pressPosition = evt.position;
            Arm(PressDelaySeconds);
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.pointerId != _pressPointerId) return;
            _pressPointerId = -1;
            CancelPending();
        }

        // The element whose tooltip belongs to this point: the first one from the pick upwards that
        // has text, has not handed its hold to a gesture, and is still in the panel.
        private VisualElement Resolve(Vector2 panelPosition)
        {
            var picked = _root.panel?.Pick(panelPosition);

            for (var element = picked; element != null; element = element.parent)
            {
                if (element.ClassListContains(LongPressGesture.PressTakenUssClassName)) return null;
                if (!string.IsNullOrEmpty(element.tooltip)) return element;
            }

            return null;
        }

        private void Arm(float delaySeconds)
        {
            var delayMs = (long)(delaySeconds * 1000f);

            // ONE scheduled item for this service's whole life, re-armed rather than replaced: a
            // paused item stays registered with the panel's scheduler, and the pointer crosses
            // dozens of controls a second. The same rule both gesture types carry.
            if (_pending == null) _pending = _root.schedule.Execute(Fire).StartingIn(delayMs);
            else _pending.ExecuteLater(delayMs);
        }

        private void Fire()
        {
            var target = _candidate;
            if (target == null) return;

            // A pooled row rebound under the pointer is gone by the time the timer lands, and
            // opening against it would anchor the tooltip to a rect nothing occupies any more.
            if (target.panel == null)
            {
                _candidate = null;
                return;
            }

            _tooltip.Open(Compose(target), target.worldBound);
        }

        // The text plus the shortcut that runs the same thing, resolved now rather than stored. A
        // control with no registered shortcut, or one currently bound to nothing, gets the text
        // alone - never an empty pair of brackets.
        private string Compose(VisualElement element)
        {
            var text = element.tooltip;

            var shortcutId = _shortcuts?.TryGetShortcutId(element.name);
            if (string.IsNullOrEmpty(shortcutId)) return text;

            var display = _keybindings?.GetDisplay(shortcutId);
            return string.IsNullOrEmpty(display) ? text : $"{text} ({display})";
        }

        private void Dismiss()
        {
            CancelPending();
            _candidate = null;
            _tooltip.Hide();
        }

        private void CancelPending() => _pending?.Pause();
    }
}
