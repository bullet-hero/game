# Interface sound

Split out of the project's root `CLAUDE.md`, which keeps the summary and links here.

What the game says out loud when a player presses something. `Docs/Issues/UI_SOUND_HISTORY.md` is
the design record; the shape in short:

- **One service owns every sound that is not a level's own audio** — `Services.Shared`'s
  `AppAudioService`, which is the editor's audio-preview pool (`EditorAudioService`, deleted)
  promoted to `RootScope`. A pool owned by a screen dies with it, so the sound of LEAVING a screen
  was impossible before. Its three preview consumers kept the exact contract they had: `Play` hands
  back the live `AudioSource` and they drive Pause/Resume/Stop through it.
- **One registration on the panel root serves the whole game** (`Services.Root`'s `UiSoundRouter`,
  the trick `HintRouter` already banks on), and **what a control sounds like is its USS class** —
  the same call the `--radius-*` scale makes. A button cloned into a pooled row at frame 40000
  sounds without anyone having wired it, and **an unrecognized element is silent**, so the sound
  means "you hit something pressable" rather than "you pressed". The alternative was a subscription
  in each of 190-plus view files.
- **The clips are the game's own audio presets** (the two Kenney sets, `AudioResourceId` 1-121,
  CC0, already licensed in `Assets/Settings/Licensing`), so the whole feature costs **zero extra
  bytes in a build**. `UiSoundCatalog` is the one role-to-clip map, and an entry is a clip AND a
  **gain** (`UiSoundEntry`, 0 to 1, multiplying into the channel rather than replacing it): the
  library was recorded for nobody in particular, so two clips that both suit their roles can sit a
  long way apart in loudness, and balancing that by editing the .ogg would fork the asset from the
  set it came from. It is also what lets two roles share a clip and still differ - Close and Confirm
  are the same glass, and confirming is the louder of the two. **One clip per role, no variation and
  no pitch jitter**: the sound accompanies a press the player already made and must not become
  something they listen TO.
- **A ROLE MAY SHIP SILENT, AND HOVER DOES.** A pointer crossing a button is the most frequent event
  the interface can react to, and reacting to it is what became tiring first. It is said with
  `AudioResourceId.Null` in the catalog - not a missing entry, which reads as an oversight, and not
  a deleted role, which would take the router's hover handling with it.
- **THE EDITOR SOUNDS ITS OUTCOMES AND NEVER ITS ACTIONS** — it saved, it refused, it stepped back,
  it removed something, it changed mode. No click, no hover, no open, no close: a player meets a
  menu button a few times a session, an author meets the editor for hours, and the same rate of
  feedback is fatigue. Viewport clicks, gizmo and timeline drags, scrubbing, hierarchy rows, field
  edits, the transport and beat tapping are all silent by design. `Services.GameEditor`'s
  `EditorSoundService` is the only thing that sounds there.
- **`UiSoundPolicy` is where that rule lives, and it is asked inside `PlayUi`** rather than in the
  router — the router is not the only caller (the shared modals, `BusyGateService` and the editor's
  delete all reach the service directly, from both scales), so a gate in the router would be a rule
  with three holes in it.
- **Which scale is live is STATE pushed by `RootChildService`**, the third thing pushed that way
  after `ShortcutContext` and `OrientationContext`, sourced from a `protected virtual` on
  `RootChildLifetimeScope`. Two members rather than that enum's three: a running level's HUD is the
  shell's interface drawn over a level and answers exactly as the menu does.
- **Refusals come from `UserLogger`, at `Warn` and above.** There is no single "something was
  refused" observable in this project, but every refusal already goes through `WarnKey`/`ErrorKey` -
  and until now only two views inside the editor screen subscribed, so a warning raised anywhere
  else was invisible AND inaudible. **`BusyGateService.TryEnter` sounds its refusal too**: "dropped
  silently" was right about not starting a second write and wrong about saying nothing, since no
  save and no answer is indistinguishable from a button that does not work.
- **Two faders, and they differ in what they SOUND rather than in how loud they are** -
  `UserSettings.Audio.UI` and `Audio.EditorUI`, both default **0.5**. An editor preview of a level's
  audio resource plays under `Audio.Game` instead: it is the level's content, not the interface.
  Master stays `AudioListener.volume`, so a source's own volume is the CATEGORY alone.
- **Volume is PULLED at the moment of playing, never pushed** — unlike everything `AudioApplier`
  writes, a one-shot has no state to keep. It also makes the sliders live, the push path being
  debounced behind the `settings.json` write.
