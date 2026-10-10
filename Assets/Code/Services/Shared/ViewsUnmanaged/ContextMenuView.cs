using System;
using System.Collections.Generic;
using BH.Services.Shared.UI;
using BH.Services.Shared.Utils;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;
using BH.Services.Shared.Audio;

namespace BH.Services.Shared.ViewsUnmanaged
{
    // The game's one context menu: every surface fills this, not its own (five menus drift apart, and one
    // inside a timeline is clipped by its panel). Items are rebuilt per opening, elements pooled (a hitch on
    // a phone). The anchor is never recomputed: ContextMenuAnchor.

    /// <summary> The editor's shared context menu: a vertical list of actions, opened at a press. </summary>
    // IInitializable is load-bearing: RegisterViewUnmanaged does not register a View, so nobody runs
    // InitializeImpl; VContainer calling View.Initialize() wires the backdrop. Nothing may ALSO adopt this
    // view (the guard).
    public class ContextMenuView : View, IInitializable
    {
        private readonly VisualElement _menu;

        private readonly List<Button> _buttons = new();
        private readonly List<VisualElement> _separators = new();

        // What icon class each pooled button is currently wearing. A pooled button outlives the row
        // that set it, exactly as with `btn-dangerous1` below - and an icon left behind is worse
        // than a colour left behind, since it would name a different action than the label does.
        private readonly List<string> _buttonIcons = new();

        private readonly CompositeDisposable _disposables = new(1);
        private readonly CompositeDisposable _itemDisposables = new(8);

        private ContextMenuAnchor _anchor;
        private float2 _pressLocalPosition;
        private bool _pendingPlacement;

        /// <summary> Where the open menu was invoked, in the opening surface's own coordinates. Read
        /// it inside an item's own action - it is only meaningful while the menu that set it is the
        /// one being acted on. </summary>
        public ContextMenuAnchor Anchor => _anchor;

        private readonly AppAudioService _audio;
        private readonly KeybindingsService _keybindings;

        private IDisposable _cancelDisposable;

        public ContextMenuView(VisualElement root, AppAudioService audio,
            KeybindingsService keybindings) : base(root)
        {
            _audio = audio;
            _keybindings = keybindings;
            _menu = Root.Q<VisualElement>("context-menu");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            // Only a press on the backdrop ITSELF dismisses; checked on PointerDown so a button's own
            // ClickEvent still finds the menu in place on release.
            Root.SubscribeCallback<PointerDownEvent>(OnBackdropPointerDown).AddTo(_disposables);

            // The menu's own size is unknown until UI Toolkit has laid the new items out, and the
            // placement depends on that size (AnchoredPopupLayoutMath flips it at an edge). So it opens
            // at the press and is corrected on the first geometry pass that follows.
            _menu.RegisterCallback<GeometryChangedEvent>(OnMenuGeometryChanged);
        }

        // CLEARED, NEVER DISPOSED: adding to a DISPOSED composite disposes the subscription silently, leaving
        // a menu no press can close (a ViewParent once adopted this view and disposed it). Re-init must work.
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _menu.UnregisterCallback<GeometryChangedEvent>(OnMenuGeometryChanged);
            _itemDisposables.Clear();
            _disposables.Clear();
        }

        // Back closes the menu and nothing else: a menu is opened ON something, so the press that
        // dismisses it must not also reach the thing it was opened on. The exclusive subscription is
        // what says so - see KeybindingsService's SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings?.SubscribeCancelWindow(Hide);
        }

        protected override void HideImpl()
        {
            base.HideImpl();

            _cancelDisposable?.Dispose();
            _cancelDisposable = null;

            _pendingPlacement = false;
        }

        /// <summary>
        /// Opens the menu at <paramref name="anchor"/> with exactly these items, replacing whatever a
        /// previous opening left there. An empty list opens nothing.
        /// </summary>
        public void Open(ContextMenuAnchor anchor, IReadOnlyList<ContextMenuItem> items)
        {
            // A MODAL ANNOUNCES ITSELF, and it is the one interface sound with no press behind it.
            // Everything else here answers something the author just did; this answers the screen
            // changing under them, which on a covered screen is the whole of what happened.
            _audio.PlayUi(UiSound.Open);
            if (items == null || items.Count == 0) return;

            _anchor = anchor;
            Rebuild(items);

            // The anchor is in panel space because the surface that opened it lives in a different
            // subtree; this is the one place it becomes local to the menu.
            var local = Root.WorldToLocal(new Vector2(anchor.PanelPosition.x, anchor.PanelPosition.y));
            _pressLocalPosition = new float2(local.x, local.y);

            // Placed at the press first, so a menu that somehow never gets a geometry pass still opens
            // where the author pressed rather than in the corner.
            _menu.style.left = _pressLocalPosition.x;
            _menu.style.top = _pressLocalPosition.y;
            _pendingPlacement = true;

            Show();
        }

        private void OnBackdropPointerDown(PointerDownEvent e)
        {
            if (e.target != Root) return;
            Hide();
        }

        private void OnMenuGeometryChanged(GeometryChangedEvent e)
        {
            if (!_pendingPlacement) return;
            _pendingPlacement = false;

            var placed = AnchoredPopupLayoutMath.Resolve(_anchor.PanelPosition,
                new float2(_menu.resolvedStyle.width, _menu.resolvedStyle.height),
                new float2(Root.resolvedStyle.width, Root.resolvedStyle.height));

            _menu.style.left = placed.x;
            _menu.style.top = placed.y;
        }

        // Rented from grow-only lists, click handlers rebound per opening (one Button carries a different
        // action each time); rented elements are brought to the front in order.
        private void Rebuild(IReadOnlyList<ContextMenuItem> items)
        {
            _itemDisposables.Clear();

            foreach (var button in _buttons) button.style.display = DisplayStyle.None;
            foreach (var separator in _separators) separator.style.display = DisplayStyle.None;

            var buttonIndex = 0;
            var separatorIndex = 0;

            foreach (var item in items)
            {
                if (item.IsSeparator)
                {
                    var separator = RentSeparator(separatorIndex++);
                    separator.style.display = DisplayStyle.Flex;
                    separator.BringToFront();
                    continue;
                }

                var element = RentButton(buttonIndex++);
                element.text = string.IsNullOrEmpty(item.Shortcut)
                    ? item.Label
                    : $"{item.Label}    {item.Shortcut}";

                // WRITTEN PER OPENING, never at creation: a pooled Button would keep the previous row's
                // colour.
                element.EnableInClassList("btn1", !item.Destructive);
                element.EnableInClassList("btn-dangerous1", item.Destructive);

                ApplyIcon(element, buttonIndex - 1, item.IconClass);

                element.SetEnabled(item.Enabled);
                element.style.display = DisplayStyle.Flex;
                element.BringToFront();

                if (!item.Enabled) continue;

                var action = item.Action;
                element.SubscribeCallback<ClickEvent>(_ =>
                {
                    Hide();
                    action?.Invoke();
                }).AddTo(_itemDisposables);
            }
        }

        private Button RentButton(int index)
        {
            if (index < _buttons.Count) return _buttons[index];

            // No ground class here - Rebuild writes `btn1`/`btn-dangerous1` per opening, since a
            // pooled button outlives the row that set its colour.
            var button = new Button();
            button.AddToClassList("context-menu-item");
            _menu.Add(button);
            _buttons.Add(button);
            _buttonIcons.Add(null);
            return button;
        }

        // THE PICTURE IS A BACKGROUND, not Button.iconImage (an asset property; rows are built in assemblies
        // with no assets): the stylesheet owns the icon set. `--icon` only while it has one, so no empty
        // gutter.
        private void ApplyIcon(VisualElement element, int index, string iconClass)
        {
            var current = index < _buttonIcons.Count ? _buttonIcons[index] : null;
            if (!string.IsNullOrEmpty(current)) element.RemoveFromClassList(current);
            if (!string.IsNullOrEmpty(iconClass)) element.AddToClassList(iconClass);

            element.EnableInClassList("context-menu-item--icon", !string.IsNullOrEmpty(iconClass));
            if (index < _buttonIcons.Count) _buttonIcons[index] = iconClass;
        }

        // Same two-element shape every horizontal rule in this project's UXML uses: a spacer holding a
        // thin line, so the rule's own thickness and the space around it are separate decisions.
        private VisualElement RentSeparator(int index)
        {
            if (index < _separators.Count) return _separators[index];

            var separator = new VisualElement { name = "context-menu-separator" };
            separator.AddToClassList("border-horizontal1");

            var line = new VisualElement();
            line.AddToClassList("border-line-horizontal2");
            separator.Add(line);

            _menu.Add(separator);
            _separators.Add(separator);
            return separator;
        }
    }
}