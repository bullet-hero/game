# Engine-level settings: the appliers

Split out of `Assets/Code/Services/Root/Services/CLAUDE.md`, which keeps the summary and links here.

How a `UserSettings` value that is not gameplay reaches the engine: `SettingsApplier` owns WHEN, and
three appliers of one shape own WHERE (`AntiAliasingApplier`, `DisplayApplier`, `AudioApplier`), each
applied and restored the same way. All live in `Services.Root/Services/`: `Services/SettingsApplier.cs`,
`Services/AntiAliasingApplier.cs`, `Services/DisplayApplier.cs`, `Services/AudioApplier.cs`.

## `SettingsApplier`

- **The only consumer of `GameData.OnSettingsChanged` for engine-level (non-gameplay) settings**:
  `GraphicsSettings`' target framerate (vsync is NOT written here - `DisplayApplier` owns it, from
  `UserSettings.Graphics.Display`), the effect switches, the language, the display group (render
  scale, window mode, resolution, vsync) through `DisplayApplier`, the audio through `AudioApplier`,
  and the anti-aliasing group through `AntiAliasingApplier`. Add new engine-level settings reactions
  here, not by having UI code poke `Application`/`QualitySettings` directly.
- **Its `Initialize` runs BEFORE `settings.json` is read**, so what it pushes at boot (anti-aliasing,
  audio, language) is the model's defaults, corrected a step later by the `OnSettingsChanged` that
  `PullSettings` raises. The display is deliberately NOT pushed at boot (`ApplyDisplay` - a queued boot
  `Screen.SetResolution` would win over the real settings).
- **It also picks the Han form of Chinese text** for both text engines (`IsTraditionalChinese`,
  `HanLanguageTag`) - `Docs/Architecture/CJK_FONTS.md`.

## Anti-aliasing is authored as a setting

`UserSettings.Graphics.AntiAliasing` (SDK), applied by `AntiAliasingApplier`.

- **A phone defaults to no anti-aliasing** (`GameSavesFlow.ApplyPlatformGraphics`, on a fresh settings
  file and on every graphics reset). MSAA is out because the level renders into an offscreen target,
  URP takes the camera's MSAA from that target, and on a release build MSAA 2x cost the phone its
  60 fps while FXAA left the GPU half idle - `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md`. FXAA, the
  phone default before that, is out because it keeps URP's post-processing pass scheduled on levels
  whose own stack is off (see the coupling below), for edges a ~400 ppi panel barely shows. A
  settings file already on disk keeps whatever it holds.
- **MSAA is the model's default and the desktop's**, and the reason is the shape rework rather than
  taste: level content is per-shape baked geometry, so every edge that aliases is a real geometric
  edge - the one case multisampling resolves exactly, at full sharpness, on every platform this ships
  to. It would have bought nothing back when a shape was alpha-painted into a quad.
- **FXAA is the alternative offered**, for one reason: its cost is a single full-screen pass no matter
  how much the level overdraws, while MSAA's blending resolves per sample and therefore grows with
  transparent overdraw - the trade a weak phone running the 1000-shape menu background actually
  faces.
- **TAA/STP are deliberately not offered at all**: ghosting behind fast-moving bullets is a
  readability problem in this genre, not a look preference, and the jitter fights the Glitch effects.
- **HDR ships off everywhere** (nothing drawn needs values above 1, and it doubles the bandwidth MSAA
  multiplies). Depth priming stays off unconditionally - measured as a loss on this content - so URP's
  "no priming under MSAA" rule costs nothing here.

### `AntiAliasingApplier`

- Writes `GraphicsSettings.AntiAliasing` out to the three places it actually lands: the MSAA sample
  count and the HDR switch on the shared `UniversalRenderPipelineAsset` (through `GamePlayer`'s
  `AntiAliasingUtils`, same mutate-and-restore contract as `RenderScaleUtils`), and the method itself
  on the game camera.
- **Registered as a plain singleton with no interfaces** - `SettingsApplier` owns when it applies and
  restores, and a second `Initialize`/`Dispose` on top of that would fight it.
- **The one non-obvious coupling: FXAA rides in URP's post-processing pass**, which
  `PostProcessingProvider` mirrors off the level's own `Active` data every frame - so the applier also
  sets `LevelPlayer.PostProcessingCameraPassRequired`, which keeps that pass scheduled while the stack
  itself is off. Without it the player's anti-aliasing would vanish on exactly the levels and devices
  that turn post-processing off.

## `DisplayApplier`

Window mode, window resolution and render scale, applied and restored by `SettingsApplier` the way
`AntiAliasingApplier` is. It is the ONLY writer of the URP asset's render scale: that job moved there
whole rather than gaining a second owner, and `LevelPlayerSettings`' per-device value and the
player's own COMPOSE by multiplication. Window mode and resolution get no restore - the render scale
is a shared project asset that outlives Play mode, the window is the player's own. Window, vsync and
F11: `Docs/Architecture/WINDOW_AND_DISPLAY.md`; `LowMemoryService`:
`Docs/Architecture/MEMORY_PRESSURE.md`.

## `AudioApplier`

The third of that shape, and it exists because **nothing once read `UserSettings.Audio` at all**: the
three sliders wrote `settings.json`, the file kept the value across sessions, and not one of them
reached a decibel.

- **Master** goes to `AudioListener.volume` (captured and restored, since it survives exiting Play
  mode).
- **Game** goes to `LevelPlayer.GameVolume`, which MULTIPLIES into the per-track volume
  `BuildAudioJob` computes - a write there would discard the level's own authored `Volume` keyframes.
- **UI and Editor UI are not applied here**: `Services.Shared`'s `AppAudioService` reads them per
  sound through its `AudioChannel` (`Docs/Architecture/INTERFACE_SOUND.md`).
