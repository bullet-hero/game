using System;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    // The long half of the hint system: a header and a scrolling body, for the things that cannot
    // be said in a tooltip - spans and anchors, the seed tiers, the beat grid, the timeline tools,
    // Raw, Rules, Prefab Mode. It is the project's ordinary modal, shape for shape, so it dismisses
    // three ways plus Escape and needs no explanation of its own.
    //
    // It is a SEPARATE VIEW from the tooltip rather than one view with two layouts, which is what
    // was asked for and is also what keeps either one free to change: a tooltip is placed and
    // transient, a window is centred and modal, and the only thing they share is where the text
    // came from.
    //
    // Registered in RootChildLifetimeScope, not in a screen's scope, so a help affordance can never
    // be missing from exactly the screen someone is trying to learn.

    /// <summary> Full-screen modal showing one hint's header and body. </summary>
    // IInitializable is load-bearing, not decoration: an unmanaged view is normally initialized by
    // the ViewParent that AddChild's it, and nothing AddChild's these two - they belong to the
    // screen rather than to any one of its views. Implementing it makes VContainer call
    // View.Initialize() (the signatures match), which is the only thing that runs InitializeImpl
    // and therefore the only thing that wires the close button, the cancel button and the
    // backdrop. StatsOverlayView is registered here for the same reason and uses the same trick.
    public class HintWindowView : View, IInitializable
    {
        private readonly HintService _hints;
        private readonly KeybindingsService _keybindings;

        private readonly Label _title;
        private readonly Label _body;
        private readonly ScrollView _scroll;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(4);
        private IDisposable _cancelDisposable;

        public HintWindowView(VisualElement root, HintService hints, KeybindingsService keybindings)
            : base(root)
        {
            _hints = hints;
            _keybindings = keybindings;

            _title = Root.Q<Label>("hint-window-title");
            _body = Root.Q<Label>("hint-window-body");
            _scroll = Root.Q<ScrollView>("hint-window-scroll");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            // Every hint is rich text - the first localized strings in this project that carry
            // markup at all - and enableRichText cannot be set from USS.
            _title.enableRichText = true;
            _body.enableRichText = true;

            // A hint is reference text, so it has to be copyable - a Label is not selectable by
            // default and swallows the Ctrl+C that would otherwise work. Focusable as well, because
            // the copy shortcut is delivered to the focused element.
            _body.focusable = true;
            _body.selection.isSelectable = true;

            // The stock selection colour is an opaque-ish blue that swallows the text under it, and
            // a selectable Label selects a word on the first click - so an ordinary tap on the body
            // made a line unreadable. The tint is the project's own focus blue at a third of its
            // strength, which marks the range without covering the glyphs.
            _body.selection.selectionColor = SelectionTint;
        }

        /// <summary> Selection highlight for the body, `--color-btn-background-focused` at a third
        /// of its strength. Set from code because UI Toolkit exposes no USS property for it. </summary>
        private static readonly Color SelectionTint = new Color32(55, 93, 138, 90);

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _cancel.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            _body.SubscribeCallback<PointerUpLinkTagEvent>(OnLinkClicked).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
        }
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancel(Hide);
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;

            _title.text = string.Empty;
            _body.text = string.Empty;
        }

        /// <summary> Resolves <paramref name="key"/>'s header/body pair and shows them. </summary>
        public void Open(string key)
        {
            if (_hints.TryResolveWindow(key, out var header, out var body))
            {
                _title.text = header;
                _body.text = body;
            }
            else
            {
                // Shown rather than swallowed: an empty window says nothing about which hint is
                // missing, and the key is what whoever fixes it needs. HintService has already
                // warned to the console, once.
                _title.text = "Missing hint";
                _body.text = key;
            }

            // A window reopened after being scrolled must start at the top, or the second hint
            // opens halfway down its own text.
            _scroll.scrollOffset = UnityEngine.Vector2.zero;
            Show();
        }

        // A `<link=...>` in a body is one of two things, told apart by the scheme and nothing else:
        // an ADDRESS, which opens in the player's browser, or another hint's BASE key, which opens
        // here. One tag for both because they are one thing to a reader - a coloured run of text
        // that goes somewhere - and colour is the only affordance available either way, runtime UI
        // Toolkit having neither cursors nor text decoration (`--color-link`, Style.uss).
        //
        // Opening a KEY is deferred by one frame on purpose: the click arrives while the text
        // element is still laid out around the link that produced it, and replacing that text
        // inside its own event is how a pointer event ends up resolved against geometry that no
        // longer exists. An address does not touch this window at all, so it needs no deferral.
        private void OnLinkClicked(PointerUpLinkTagEvent evt)
        {
            var target = evt.linkID;
            if (string.IsNullOrEmpty(target)) return;

            if (IsAddress(target))
            {
                Application.OpenURL(target);
                return;
            }

            Root.schedule.Execute(() => Open(target));
        }

        // Only the two schemes a browser is asked to open. A localization key cannot start with
        // either - the grammar is lowercase segments joined by `_` and carries no `:` at all - so
        // this can never mistake one for the other.
        private static bool IsAddress(string target)
            => target.StartsWith("https://", StringComparison.Ordinal)
               || target.StartsWith("http://", StringComparison.Ordinal);

        private void OnCloseClicked(ClickEvent evt) => Hide();
    }
}
