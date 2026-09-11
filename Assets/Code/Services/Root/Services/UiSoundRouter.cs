using System;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Audio;
using UniRx;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // ONE REGISTRATION, ON THE PANEL ROOT, AND EVERY BUTTON IN THE GAME SOUNDS. That is the payoff
    // HintRouter already banks on and the reason this is a router rather than a line in each view:
    // every screen, every modal and every pooled row is a descendant of this one element, so a
    // button cloned into a list at frame 40000 is handled exactly like one authored in UXML, and
    // over 190 view files were never touched.
    //
    // WHAT IT LISTENS TO IS TWO EVENTS AND TWO SERVICES, and each answers something the others
    // cannot: ClickEvent is the pointer, NavigationSubmitEvent is the gamepad and the keyboard
    // (without it, driving the menu with a pad is silent), Cancel is Escape and a pad's Back, and
    // UserLogger is where every refusal in this project is already said out loud.
    //
    // HOVER IS NOT AMONG THEM, AND NOT BECAUSE ITS CLIP IS SILENT. It shipped as a role with no clip
    // (UiSoundCatalog), which left the pointer work in place: every mouse move over the panel
    // resolved a control, walked up to four ancestors and compared it against the last one, to end
    // in a lookup that plays nothing. A sound the design refuses is better expressed by not
    // listening for it - the pointer callbacks are gone, and returning hover would mean a decision
    // to write them again rather than filling one table cell.
    //
    // IT LISTENS TO NO ChangeEvent, AND THAT IS THE RULE RATHER THAN AN OMISSION. A value is not a
    // press: a Toggle written from code raises exactly the change a pressed one does, so answering
    // the change made the game click at boot, when SettingsView pushes every control from the
    // settings file. A real Toggle's press reaches this router as a ClickEvent on its checkmark and
    // resolves through `toggle1` on the ancestor walk, so nothing was lost with the callback.
    //
    // EVERY CALLBACK IS PASSIVE - TrickleDown so nothing further down can hide an event from us,
    // and nothing is ever consumed. Sound is never a reason a press stops working.
    //
    // IN THE EDITOR IT IS SILENT, WHOLE. Not quieter - silent. An author meets these controls for
    // hours rather than seconds, so the editor sounds its OUTCOMES instead (Services.GameEditor's
    // EditorSoundService), and mixing the two would put a click under every one of them.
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

        // THERE IS NO EDITOR GATE IN THIS FILE, deliberately. UiSoundPolicy answers that inside
        // AppAudioService.PlayUi, past which nothing can make an interface sound - so the shared
        // modals, the busy slot and the editor's own delete obey the same rule this router does. A
        // second check here would be a second answer, and the shape KeyBindingMask's header
        // rejects: it can disagree with the one thing that decides.
        //
        // WHAT THIS FILE DOES SAY IS WHERE THE SOUND CAME FROM. Every input callback below passes
        // UiSoundOrigin.Control, because it heard the press rather than its result - and the role
        // alone cannot carry that: a .btn-check1 resolves to Switch exactly like the editor's own
        // mode change does, so the transport clicked while being documented as silent. OnLogged is
        // the one callback here that is an outcome and keeps the default.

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

        // EVERY REFUSAL IN THIS PROJECT IS ALREADY SAID HERE, through UserLogger's WarnKey/ErrorKey
        // - a load that was cancelled, a rule that rejected a value, a clipboard paste that landed
        // nothing. Until now only two views in the editor screen subscribed, so a warning raised
        // anywhere else was invisible AND inaudible. This is the one place the editor is not
        // silent, and it is the whole reason the feature is worth having there.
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