using System;
using System.Threading;
using BH.Services.Shared.UI;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Shared.ViewsUnmanaged
{
    // ONE PROMPT, TWO SCREENS, and it is built by hand rather than registered in a scope for the
    // reason LoadingImageView already is: both level browsers live in different assemblies with
    // different scopes, and a shared modal that had to be registered twice would be two
    // registrations that can disagree. Each browser constructs one over its own element.
    //
    // IT IS RAISED BEFORE THE SCOPE SWITCH, which is the whole design of the feature: the passphrase
    // is cached first, so by the time the game or the editor starts loading, the level opens without
    // anything downstream knowing it was ever protected. Asking afterwards would mean a prompt over
    // a half-built screen, or a load that has to be unwound.
    //
    // THE LEVEL CARD STAYS VISIBLE BEHIND IT. metadata.json is never encrypted, so the name, the
    // description and the cover are all readable without the passphrase - a prompt that blacked the
    // level out would be hiding information it already has.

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

            // ON A PHONE THE WINDOW ASKS INSTEAD, and this prompt is the reason it had to learn to
            // mask: a focused field raises the system keyboard over the layout, and this one sits in
            // the middle of the screen, so what it is asking for ends up underneath the keys being
            // pressed. The window is a bar pinned to the top and carries the field's own
            // isPasswordField with it, so the passphrase is no more visible there than it is here.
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
