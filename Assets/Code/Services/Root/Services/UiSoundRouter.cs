using System;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Audio;
using UniRx;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // One registration on the panel root sounds every button. Listens to ClickEvent, NavigationSubmitEvent,
    // Cancel and UserLogger; no hover, no ChangeEvent (a value is not a press); passive, TrickleDown.
    // Silent in the editor, whole. Why: Docs/Architecture/INTERFACE_SOUND.md
    public sealed class UiSoundRouter : IInitializable, IDisposable
    {
        private readonly VisualElement _root;
        private readonly AppAudioService _audio;
        private readonly KeybindingsService _keybindings;
        private readonly UserLogger _logger;

        private readonly CompositeDisposable _disposables = new();
        private IDisposable _cancel;

        public UiSoundRouter(ScreenPanel panel, AppAudioService audio,
            KeybindingsService keybindings, UserLogger logger)
        {
            _root = panel.Root;
            _audio = audio;
            _keybindings = keybindings;
            _logger = logger;
        }

        public void Initialize()
        {
            _root.RegisterCallback<ClickEvent>(OnClick, TrickleDown.TrickleDown);
            _root.RegisterCallback<NavigationSubmitEvent>(OnSubmit, TrickleDown.TrickleDown);

            _cancel = _keybindings.SubscribeCancel(OnCancel);

            _logger.OnLogged.Subscribe(OnLogged).AddTo(_disposables);
        }

        public void Dispose()
        {
            _root.UnregisterCallback<ClickEvent>(OnClick, TrickleDown.TrickleDown);
            _root.UnregisterCallback<NavigationSubmitEvent>(OnSubmit, TrickleDown.TrickleDown);

            _cancel?.Dispose();
            _cancel = null;

            _disposables.Dispose();
        }

        // No editor gate here: UiSoundPolicy decides inside AppAudioService.PlayUi, and a second check
        // could disagree. Every input callback passes UiSoundOrigin.Control; OnLogged is an outcome.

        private void OnClick(ClickEvent evt)
        {
            if (evt.target is not VisualElement element) return;
            if (!UiSoundClassifier.TryResolveClick(element, out var sound)) return;

            _audio.PlayUi(sound, UiSoundOrigin.Control);
        }

        private void OnSubmit(NavigationSubmitEvent evt)
        {
            if (evt.target is not VisualElement element) return;

            // A submit on something unrecognized is still a submit - the pad pressed the focused
            // thing, whatever it wears - so this one falls back to Click rather than to silence.
            var sound = UiSoundClassifier.TryResolveClick(element, out var resolved)
                ? resolved
                : UiSound.Click;

            _audio.PlayUi(sound, UiSoundOrigin.Control);
        }

        private void OnCancel() => _audio.PlayUi(UiSound.Back, UiSoundOrigin.Control);

        // Every refusal is said through UserLogger's WarnKey/ErrorKey: the editor's one sound.
        private void OnLogged(UserLogger.Entry entry)
        {
            switch (entry.Type)
            {
                case UserLogger.Type.Warn:
                case UserLogger.Type.Error:
                case UserLogger.Type.Fatal:
                    _audio.PlayUi(UiSound.Error);
                    break;
            }
        }
    }
}