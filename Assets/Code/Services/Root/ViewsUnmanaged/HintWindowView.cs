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
    // The long half of the hint system: header and scrolling body. A separate view from the tooltip (placed
    // and transient vs centred and modal), registered app-wide so a help affordance is never missing from the
    // screen someone is trying to learn.

    /// <summary> Full-screen modal showing one hint's header and body. </summary>
    // IInitializable is load-bearing: nothing AddChild's these views, so VContainer calling View.Initialize()
    // is the only thing that runs InitializeImpl (close, cancel, backdrop). StatsOverlayView does the same.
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

        }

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
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets for this.
        protected override bool DetachWhenHidden => true;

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
                _title.text = _hints.MissingTitle;
                _body.text = key;
            }

            // A window reopened after being scrolled must start at the top, or the second hint
            // opens halfway down its own text.
            _scroll.scrollOffset = UnityEngine.Vector2.zero;
            Show();
        }

        // A <link> is an ADDRESS (opens in the browser) or another hint's BASE key (opens here), told apart
        // by scheme only. A KEY opens one frame later: replacing the text inside its own click event resolves
        // the pointer against geometry that no longer exists.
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