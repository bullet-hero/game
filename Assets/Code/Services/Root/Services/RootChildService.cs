using System;
using System.Collections.Generic;
using BH.Core.Models;
using BH.Services.Shared;
using BH.Services.Shared.Audio;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Keybindings;
using SimpleUITK;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // WHAT A SCREEN OWNS IS ITS LAYER AND NOTHING ELSE. The panel, the safe-area walk and the
    // control core's UI root all belong to `RootScope` now and are set up once per session - this
    // service used to hand each of them the screen's own panel root, because there was one panel per
    // screen. Three things are still per-screen: which views are registered, which shortcut context
    // is live, and which orientation context is - and the last two are pushed the same way for the
    // same reason, so that between two screens the neutral answer is what is live.
    public class RootChildService : IInitializable, IDisposable
    {
        private readonly ViewLayer _layer;
        private readonly KeybindingsService _keybindings;
        private readonly ControlService _controls;
        private readonly OrientationService _orientation;
        private readonly AppAudioService _audio;
        private readonly ShortcutContext _context;
        private readonly OrientationContext _orientationContext;
        private readonly UiSoundScale _uiSoundScale;
        private readonly IReadOnlyList<View> _views;

        public RootChildService(ViewLayer layer, KeybindingsService keybindings,
            ControlService controls, OrientationService orientation, AppAudioService audio,
            ShortcutContext context, OrientationContext orientationContext,
            UiSoundScale uiSoundScale, IReadOnlyList<View> views)
        {
            _layer = layer;
            _keybindings = keybindings;
            _controls = controls;
            _orientation = orientation;
            _audio = audio;
            _context = context;
            _orientationContext = orientationContext;
            _uiSoundScale = uiSoundScale;
            _views = views;
        }

        public void Initialize()
        {
            // Before the views, not after: a view that subscribes to one of its own shortcuts in
            // Initialize must find the dispatcher already pointed at this screen.
            _keybindings.SetContext(_context);

            // Which screen is live decides whose orientation wins: the player's in the shell, the
            // level author's inside a level, and nobody's in the editor - it is locked horizontal.
            _orientation.SetContext(_orientationContext);

            // And whose fader its interface sounds are played at - the shell's everywhere but the
            // editor, which sounds only its outcomes and does it at its own level.
            _audio.SetScale(_uiSoundScale);

            // THE LAYER, NOT THE PANEL. `ControlPointerGuard` resolves "the one element the game is
            // played through" (the `control-surface` class - the game screen, the editor's viewport)
            // out of what it is handed, and that element only exists inside a screen. Handed the panel
            // root instead, it finds nothing, falls back to the root itself, and then every pick lands
            // on something deeper than the root - which reads as "the pointer is over the UI" over the
            // whole screen and leaves the avatar with no input at all.
            _controls.SetUiRoot(_layer.Root);

            _layer.Register(_views);
        }

        // Every view's teardown touches its own VisualElements, so this must run while the layer's
        // subtree is still in the panel - which is exactly the order `ViewLayer.Dispose` guarantees.
        // What keeps the panel itself alive for it is that the panel outlives every screen now.
        public void Dispose()
        {
            _controls.ClearUiRoot(_layer.Root);
            _layer.Dispose();

            // Back to Global rather than left pointing at a screen that no longer exists: between two
            // screens no screen-specific shortcut may fire.
            _keybindings.SetContext(ShortcutContext.Global);

            // Back to the shell for the same reason: between two screens no level's preference may
            // still be steering the device.
            _orientation.SetContext(OrientationContext.Shell);

            // Same again: a sound made between two screens is the shell's, and leaving the editor
            // must not leave the whole game answering to the editor's fader.
            _audio.SetScale(UiSoundScale.Shell);
        }
    }
}