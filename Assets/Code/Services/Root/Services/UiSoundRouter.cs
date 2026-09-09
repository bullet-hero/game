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
    // WHAT IT LISTENS TO IS FOUR EVENTS AND TWO SERVICES, and each answers something the others
    // cannot: ClickEvent is the pointer, NavigationSubmitEvent is the gamepad and the keyboard
    // (without it, driving the menu with a pad is silent), ChangeEvent<bool> is the real Toggle
    // (whose click lands on a checkmark that is not the control), Cancel is Escape and a pad's
    // Back, and UserLogger is where every refusal in this project is already said out loud.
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

        private VisualElement _hovered;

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
            _root.RegisterCallback<ChangeEvent<bool>>(OnToggled, TrickleDown.TrickleDown);
            _root.RegisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            _root.RegisterCallback<PointerLeaveEvent>(OnPointerLeave, TrickleDown.TrickleDown);

            _cancel = _keybindings.SubscribeCancel(OnCancel);

            _logger.OnLogged.Subscribe(OnLogged).AddTo(_disposables);
        }

        public void Dispose()
        {
            _root.UnregisterCallback<ClickEvent>(OnClick, TrickleDown.TrickleDown);
            _root.UnregisterCallback<NavigationSubmitEvent>(OnSubmit, TrickleDown.TrickleDown);
            _root.UnregisterCallback<ChangeEvent<bool>>(OnToggled, TrickleDown.TrickleDown);
            _root.UnregisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            _root.UnregisterCallback<PointerLeaveEvent>(OnPointerLeave, TrickleDown.TrickleDown);

            _cancel?.Dispose();
            _cancel = null;

            _disposables.Dispose();
        }

        // THERE IS NO EDITOR GATE IN THIS FILE, deliberately. UiSoundPolicy answers that inside
        // AppAudioService.PlayUi, past which nothing can make an interface sound - so the shared
        // modals, the busy slot and the editor's own delete obey the same rule this router does. A
        // second check here would be a second answer, and the shape KeyBindingMask's header
        // rejects: it can disagree with the one thing that decides.

        private void OnClick(ClickEvent evt)
        {
            if (evt.target is not VisualElement element) return;
            if (!UiSoundClassifier.TryResolveClick(element, out var sound)) return;

            _audio.PlayUi(sound);
        }

        private void OnSubmit(NavigationSubmitEvent evt)
        {
            if (evt.target is not VisualElement element) return;

            // A submit on something unrecognized is still a submit - the pad pressed the focused
            // thing, whatever it wears - so this one falls back to Click rather than to silence.
            var sound = UiSoundClassifier.TryResolveClick(element, out var resolved)
                ? resolved
                : UiSound.Click;

            _audio.PlayUi(sound);
        }

        // A real Toggle's click lands on its checkmark, which carries none of the control classes,
        // so the change is what identifies it. Only .toggle1-shaped controls reach this - a Slider
        // reports ChangeEvent<float> and is deliberately unheard, a continuous drag being a stream
        // of changes rather than an act.
        private void OnToggled(ChangeEvent<bool> evt)
        {
            if (evt.target is not VisualElement element) return;
            if (element is not Toggle) return;

            // The classifier carries this guard for everything that goes through it; a Toggle does
            // not, so it repeats it. A disabled Toggle can still be written to in code, and that is
            // a change nobody made.
            if (!element.enabledInHierarchy) return;

            _audio.PlayUi(UiSound.Switch);
        }

        // Hover is resolved off PointerMove rather than PointerEnter because only a bubbling event
        // reaches one registration on the root. The guard against retriggering is the resolved
        // CONTROL, not the target: moving across a button's own label changes the target twice
        // without leaving the button.
        private void OnPointerMove(PointerMoveEvent evt)
        {
            // Fully qualified: UnityEngine has a PointerType of its own and it is not this one -
            // the same collision HintRouter spells out. A finger has no hover, and on a touch
            // screen the "enter" arrives with the press, so it would double every tap.
            if (evt.pointerType != UnityEngine.UIElements.PointerType.mouse) return;

            var element = evt.target as VisualElement;
            if (element == null || !UiSoundClassifier.TryResolveControl(element, out var control, out _))
            {
                _hovered = null;
                return;
            }

            if (ReferenceEquals(control, _hovered)) return;

            _hovered = control;
            _audio.PlayUi(UiSound.Hover);
        }

        // Leaving the panel forgets the control, so coming back to the same button sounds again.
        private void OnPointerLeave(PointerLeaveEvent evt)
        {
            if (ReferenceEquals(evt.target, _root)) _hovered = null;
        }

        private void OnCancel() => _audio.PlayUi(UiSound.Back);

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
