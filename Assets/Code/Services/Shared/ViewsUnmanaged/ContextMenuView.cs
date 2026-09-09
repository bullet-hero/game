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
    // The editor's one context menu. Every surface that has one - the viewport, the timelines, and
    // whatever comes next - fills this rather than building its own, which is the difference between a
    // menu and five menus that drift apart. It used to live inside BaseTimelineView, which is why it
    // could not leave the timeline it was declared in: an absolutely-positioned element is still
    // clipped by its own panel, so a menu opened on a hierarchy row would have been cut at the panel
    // edge. Declared last in EditorScreen.uxml, over every modal, since a menu is opened ON something.
    //
    // Items are rebuilt per opening rather than registered once, because what a surface offers depends
    // on what was under the press and on what is selected. The elements themselves are pooled: a menu
    // opens on every right-click, and reallocating a handful of Buttons each time is the kind of churn
    // that shows up as a hitch on a phone rather than as a profiler line.
    //
    // Where it opens comes from the anchor and is never recomputed - see ContextMenuAnchor for why the
    // editor running underneath an open menu makes that a correctness rule rather than a nicety.

    /// <summary> The editor's shared context menu: a vertical list of actions, opened at a press. </summary>
    // IInitializable is load-bearing, not decoration, and it is what replaced the AddChild EditorView
    // used to make: RegisterViewUnmanaged does not register a view AS a View, so RootViewsService
    // never sees it, and an unmanaged view nobody adopts never runs InitializeImpl. Implementing it
    // makes VContainer call View.Initialize() - the signatures match - which is the only thing that
    // wires the backdrop and the geometry pass. HintWindowView and StatsOverlayView use the same
    // trick, and nothing may ALSO adopt this view: InitializeManaged skips the guard Initialize keeps.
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

            // Only a press landing on the backdrop ITSELF dismisses the menu - the menu and its
            // buttons are descendants, so a press on one of those has the button as its target.
            // Checked on PointerDown rather than on ClickEvent so a button press still sees the menu
            // in place when its own ClickEvent fires on release.
            Root.SubscribeCallback<PointerDownEvent>(OnBackdropPointerDown).AddTo(_disposables);

            // The menu's own size is unknown until UI Toolkit has laid the new items out, and the
            // placement depends on that size (AnchoredPopupLayoutMath flips it at an edge). So it opens
            // at the press and is corrected on the first geometry pass that follows.
            _menu.RegisterCallback<GeometryChangedEvent>(OnMenuGeometryChanged);
        }

        // CLEARED, NEVER DISPOSED, and the difference is only visible after a mistake elsewhere:
        // Clear() disposes everything the composite holds exactly as Dispose() does, but leaves the
        // composite usable - while adding to a DISPOSED one disposes the new subscription on the
        // spot, silently. That is what an accidental second owner already cost once: a ViewParent
        // adopting this app-wide view disposed it on its own teardown, and every later opening then
        // wired a backdrop and item clicks that were dead on arrival, leaving a menu no press could
        // close. Re-initializing has to be able to work, whether or not anything should be doing it.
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

        // Elements are rented from lists that only ever grow, and their click handlers are rebound per
        // opening: the same Button carries a different action every time the menu is filled, so a
        // handler registered once would run whichever action that row happened to hold when it was
        // created. Rented elements are also brought to the front in order, since a reused one sits
        // wherever its first use put it.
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

                // WRITTEN PER OPENING, never once at creation: the same pooled Button carries a
                // different row every time the menu is filled, so a class added when it was rented
                // would leave the previous row's colour on whatever lands there next - a red Delete
                // one opening, a red Open the next.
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

        // THE PICTURE IS A BACKGROUND, not `Button.iconImage`, and that is forced rather than
        // preferred: `iconImage` is a C# property holding an asset, and a menu row is described by
        // a value type built in assemblies that hold no assets at all. A background is reachable
        // from a stylesheet, which is where the icon set already lives.
        //
        // The row keeps its `--icon` class only while it HAS one, so a row without a picture is not
        // indented past a gutter that is empty for it.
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