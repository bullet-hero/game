# AGENTS.md - Assets/Code/Services/Shared/Audio

Read `Assets/Code/Services/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


- **`Audio/`** - every sound the game makes that is NOT a level's own audio, which is the interface
  plus the editor's audio-resource previews. `AppAudioService` is the pool and the one thing that
  plays (registered in `RootScope`, not per screen - a pool owned by a screen cuts off the sound of
  leaving that screen); `UiSound` is the closed list of roles, `UiSoundCatalog` maps each to one of
  the game's own audio presets, `UiSoundClassifier` answers which role an element's USS class means,
  `UiSoundThrottle` keeps a comb of identical clips from adding up in phase, `UiSoundScale` is which
  screen is live, `UiSoundPolicy` is what that screen is allowed to say and `UiSoundSilence` holds all
  of it silent while an AI call runs. **The policy is asked
  inside `PlayUi`**, not in the router that is its loudest caller, because the shared modals,
  `BusyGateService` and the editor's delete all reach the service directly. Volume is PULLED as a
  sound starts rather than pushed by `AudioApplier`, since a one-shot has no state to keep. The
  router itself is `Services.Root`'s `UiSoundRouter` - it needs the panel root, which lives up
  there. See `Docs/Architecture/INTERFACE_SOUND.md`.
