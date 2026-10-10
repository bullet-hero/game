using System;
using System.Threading;
using BH.Services.Shared.UI;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Shared.ViewsUnmanaged
{
    // ONE PROMPT, TWO SCREENS, built by hand like LoadingImageView (two browsers, two scopes). RAISED BEFORE
    // THE SCOPE SWITCH: the passphrase is cached first, so nothing downstream knows the level was protected.
    // The card stays visible behind it: metadata.json is never encrypted.

    /// <summary> Asks for a protected level's passphrase, and answers null when the author declines. </summary>
    public class LevelPassphraseView : IDisposable
    {
        private readonly IFieldInputOpener _opener;
        private readonly KeybindingsService _keybindings;

        private readonly VisualElement _root;
        private readonly Label _title;
        private readonly TextField _field;
        private readonly Button _open;
        private readonly Button _cancel;

        private readonly CompositeDisposable _disposables = new(4);

        private UniTaskCompletionSource<string> _pending;

        // Taken while the prompt is up and dropped the moment it answers, so Back reaches THIS and
        // not the level browser under it - see KeybindingsService.SubscribeCancelWindow. Nullable
        // like the rest of this view's dependencies, since it is built by hand rather than resolved.
        private IDisposable _cancelDisposable;

        public LevelPassphraseView(VisualElement root, IFieldInputOpener opener,
            KeybindingsService keybindings = null)
        {
            _opener = opener;
            _keybindings = keybindings;
            _root = root;
            _title = root.Q<Label>("level-passphrase-title");
            _field = root.Q<TextField>("level-passphrase-field");
            _open = root.Q<Button>("level-passphrase-open");
            _cancel = root.Q<Button>("level-passphrase-cancel");

            _open.SubscribeCallback<ClickEvent>(_ => Answer(_field.value)).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(_ => Answer(null)).AddTo(_disposables);

            Hide();
        }

        /// <summary> Shows the prompt and waits. Returns the passphrase, or null when cancelled. </summary>
        public async UniTask<string> AskAsync(string levelName, string message, CancellationToken token)
        {
            // A prompt already up is answered as a cancel first: two overlapping asks would leave
            // the first one's awaiter parked forever, and a level browser can produce two clicks.
            Answer(null);

            _title.text = string.IsNullOrEmpty(message) ? levelName : $"{levelName} - {message}";
            _field.value = string.Empty;

            _root.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);

            // On a phone the input window asks instead: the system keyboard would cover a centred field. The
            // bar carries isPasswordField with it.
            if (_opener == null || !_opener.TryOpenFor(_field)) _field.Focus();

            _pending = new UniTaskCompletionSource<string>();
            _cancelDisposable = _keybindings?.SubscribeCancelWindow(() => Answer(null));

            using (token.Register(() => Answer(null)))
                return await _pending.Task;
        }

        /// <summary> Closes the prompt, answering whatever is still waiting on it. </summary>
        public void Hide()
        {
            _root.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
            Answer(null);
        }

        // The field is cleared on the way out rather than on the way in as well: what the author
        // typed has no reason to still be sitting in a text field once it has been handed over.
        private void Answer(string passphrase)
        {
            var pending = _pending;
            if (pending == null) return;

            _pending = null;
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            _root.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
            _field.value = string.Empty;

            pending.TrySetResult(passphrase);
        }

        public void Dispose()
        {
            Answer(null);
            _disposables.Dispose();
        }
    }
}
