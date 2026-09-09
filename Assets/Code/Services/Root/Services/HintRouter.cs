using System;
using BH.Services.Root.Utils;
using UniRx;
using BH.Services.Root.ViewsUnmanaged;
using BH.Services.Shared.Elements;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // ONE registration, on the panel root, and every `?` on every screen works. That is the payoff
    // of HintRequestEvent bubbling: the editor screen, both settings screens, the shared Settings
    // screen and all 22-plus modals are siblings under this root, so nothing has to opt in and a
    // button cloned into a pooled row at frame 40000 is handled exactly like one authored in UXML.
    //
    // It exists as its own type rather than as code inside either view so that neither has to reach
    // up to Root.parent for the other's business - the tooltip must close when the window opens,
    // and the tooltip's dismissal is driven by presses that land nowhere near it.
    //
    // TOOLTIP DISMISSAL LIVES HERE, and the callbacks are deliberately passive - TrickleDown so a
    // handler further down cannot hide a press from us, and nothing is ever consumed. That is the
    // difference between this and ContextMenuView, which closes on a press its own backdrop
    // swallows: a menu is modal and has earned that press, a tooltip has not. Hovering a `?` on the
    // way to a button must not cost that button its click.

    /// <summary> Routes every hint request on a screen to the surface its button asked for. </summary>
    public class HintRouter : IInitializable, IDisposable
    {
        private readonly VisualElement _root;
        private readonly HintTooltipView _tooltip;
        private readonly HintWindowView _window;
        private readonly UINavigationService _navigation;

        private IDisposable _layerDisposable;

        public HintRouter(ScreenPanel panel, HintTooltipView tooltip, HintWindowView window,
            UINavigationService navigation)
        {
            _root = panel.Root;
            _tooltip = tooltip;
            _window = window;
            _navigation = navigation;
        }

        public void Initialize()
        {
            _root.RegisterCallback<HintRequestEvent>(OnHintRequested);
            _root.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            _root.RegisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);

            // A SCREEN GOING AWAY ALSO ENDS A TOOLTIP, and nothing said so until now: dismissal was
            // driven entirely by the pointer, so a hint opened by hovering a `?` and then left
            // behind - the window closed with a button, a pad, or Escape, with the pointer never
            // moving - stayed on screen over whatever came next, anchored to an element that no
            // longer exists. The navigation layer changing is the one signal that covers every way
            // a screen or a modal can be left.
            _layerDisposable = _navigation.LayerChanged.Subscribe(_ => _tooltip.Hide());
        }

        public void Dispose()
        {
            _root.UnregisterCallback<HintRequestEvent>(OnHintRequested);
            _root.UnregisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            _root.UnregisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);

            _layerDisposable?.Dispose();
            _layerDisposable = null;
        }

        private void OnHintRequested(HintRequestEvent evt)
        {
            switch (evt.Kind)
            {
                case HintKind.Tooltip:
                    _tooltip.Open(evt.HintKey, evt.AnchorPanelRect);
                    break;

                case HintKind.Window:
                    // A tooltip left open behind a modal is a floating scrap of text over a dimmed
                    // screen, and it would outlive the window besides - nothing else closes it once
                    // the pointer is inside the modal.
                    _tooltip.Hide();
                    _window.Open(evt.HintKey);
                    break;
            }
        }

        // A press anywhere that is not the tooltip itself ends it. The press still reaches whatever
        // it landed on - closing a hint is not an action the author has to spend a click on.
        private void OnPointerDown(PointerDownEvent evt)
        {
            if (!_tooltip.IsVisible) return;
            if (_tooltip.ContainsPanelPoint(evt.position)) return;
            _tooltip.Hide();
        }

        // Moving the pointer off both the button and the tooltip ends it, which is what makes a
        // hover-opened hint behave like a hover. The tooltip is part of the test on purpose: a long
        // hint has to be reachable, so travelling onto it must not dismiss it.
        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (!_tooltip.IsVisible) return;
            // Fully qualified: UnityEngine has a PointerType too and this file needs both
            // namespaces. UI Toolkit's is a set of string constants, not an enum.
            if (evt.pointerType == UnityEngine.UIElements.PointerType.touch) return;
            if (_tooltip.ContainsPanelPoint(evt.position)) return;
            _tooltip.Hide();
        }
    }
}
