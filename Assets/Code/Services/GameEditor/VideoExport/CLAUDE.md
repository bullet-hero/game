# CLAUDE.md - Assets/Code/Services/GameEditor/VideoExport

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder
map and the assembly-wide conventions. This file is folder-local. The plan that built this is
`Docs/Plans/VIDEO_EXPORT_PLAN*.md`; what an author reads is `DocsPublic/<lang>/docs/2_editor/7_reference/18_video-export.md`.

## What it is

The editor renders the open level offline, one output frame per engine frame, and pipes raw RGBA
into the author's own ffmpeg. **ffmpeg is the only backend and is never shipped**: it is found on
the machine (`Ffmpeg/FfmpegLocator`), its version checked (`FfmpegVersion`, minimum
`FfmpegRules.MinMajor`.`MinMinor`), and an older or missing one blocks the export rather than
degrading it.

| File | Owns |
|---|---|
| `Native/NativeProcess*` | starting a process at all - see below |
| `Ffmpeg/FfmpegProbe` + `FfmpegProbeRunner` | locate, `-version`, `-encoders`, test-encode hardware encoders; result cached per APP session (static) |
| `Ffmpeg/FfmpegArguments` | the format table (container x codec, four kinds: Video, Animated, Sequence, AudioOnly) and every command line - pure, tested |
| `Ffmpeg/FfmpegEncoder` | pass 1 (frames -> temp video) and pass 2 (mux with the WAV) |
| `VideoFrameCapture` | the export camera, its render target, ordered `AsyncGPUReadback` |
| `VideoExportSession` | taking the editor over and stepping it, everything restored on `Dispose` |
| `Audio/EngineAudioPass` + `ListenerTap` | the soundtrack with effects: played in real time on GamePlayer's audio clock while the frames render, tapping the AudioListener's final mix |
| `Audio/AudioCapture` + `OfflineAudioMixer` | the fallback: the soundtrack re-mixed offline, without effects; always for sound-only formats |
| `VideoExportService` | one run, start to cleanup; the busy slot; `IPostLateTickable` |
| `RecordingPaths` | `recordings/<level id>/`, the job's `.tmp/<job>/`, default names |

## Things that are decisions, not accidents

- **`System.Diagnostics.Process` is not used, in the Editor either.** It fails in an IL2CPP player
  under this profile (`Core/Utils/PathUtils.cs`). `NativeProcess` is P/Invoke; both platform halves
  compile everywhere and only the dispatch is `#if`. Measured: under Unity's Mono, disposing a
  `FileStream` over a pipe's `SafeFileHandle` does NOT close the pipe - the child never sees end of
  input - so stdin is written through `WriteFile` and closed with `CloseHandle`. The child inherits
  exactly its three handles (`PROC_THREAD_ATTRIBUTE_HANDLE_LIST`). The Windows IL2CPP gate passed on
  2026-10-02; the POSIX half has not been run on macOS or Linux by anyone yet.
- **A listed encoder is not a working one.** `-encoders` lists what the BUILD contains (NVENC, AMF
  and QSV at once on one machine), so every hardware candidate is test-encoded before a preset may
  pick it.
- **The stepping contract** is in `VideoExportSession`'s header: `PlayData.timeLevel` is rewritten
  to the next step's time minus one delta every engine frame, so no time is ever accumulated; the
  simulation is never paused for backpressure (the main thread blocks instead), or the bot would see
  a different run than the one recorded. Real time never enters it - a slow machine renders the
  same video, later - which is why there is no lag compensation to speak of.
- **Substeps keep the bot's step the game's.** Below `VideoExportSettings.MinSimulationRate` each
  output frame is simulated in `SubstepsFor(fps)` engine frames and only the last is drawn and
  captured (`VideoFrameCapture.Apply(render: false)` switches the camera off on the others).
- **A camera of its own**, excluded from `OverlayUICompositeFeature` (`ExcludedCamera`), letterboxed
  by `camera.rect` because an offline render can afford what the game cannot. Its URP half lives in
  `GamePlayer`'s `ExportCameraUtils`, since this assembly has no URP reference.
- **Overlays are hidden by `EditorPreviewModeService.IsExporting`**, a second reason beside the
  preview key: every overlay answers `OverlaysHidden`, and `InframeCameraRectService` answers
  `IsExporting` alone (the preview keeps the bounds, an export must not).
- **The avatar is `EditorAvatarService.ExportOverride`**: none, the reflex bot (the default) or the
  warm bot, applied without arrival/departure animations; the author's toggle comes back when it is
  cleared. While it is set a hit refills the life count and does nothing else - no blink, no
  knockback.
- **The warm bot bakes inside the run**, as the `Baking` stage: after `Begin` (its route is keyed on
  the seed Begin applies), with the session HOLDING - level frozen, no avatar, since a warm bot
  without a route declines and hands the avatar to the author's controls. `Release` creates the
  avatar and seeks back. A bake that ends without a route fails the export rather than recording the
  author steering.
- **Sound with effects is recorded in REAL TIME, in parallel with the frames** (`EngineAudioPass`),
  only when the level has active track effects and `EngineAudio` is on: effects live in Unity's
  AudioMixer, which pure C# cannot reproduce. AudioRenderer was tried first and delivered zero samples
  on every frame in an IL2CPP player (2026-10-03, `empty 11237` of `pumped 11237`) - do not go back to
  it without a new measurement. The sound follows `GamePlayer`'s **audio clock**
  (`LevelPlayer.StartAudioClock`): the audio half of every built frame - which tracks are alive, their
  keys, effects and sources - is resolved at real time read off `dspTime`, while the visuals follow the
  stepped time. Sound depends on no simulated state, which is what makes the split sound. The pass
  taps the listener with `OnAudioFilterRead` (copy, then clear: the speakers stay silent), is aligned
  exactly by the clock's pinned (level time, DSP time) pair, and logs `engine sound pass: ...`. A run
  lasts max(render, range), not their sum. Costs: keyframed volume/pan/effect parameters move at the
  engine's frame rate, a track entering its span starts up to one engine frame late, and interface
  sounds made during the export land in the recording. `SoundAfterFrames` (off by default) starts
  the same clock after the last frame instead, the level frozen - for a level heavy enough that the
  parallel sound stutters; it costs the range's length on top. The window draws the two as separate
  timelines (`VideoExportProgress.Sound`), and keeps the last frame frozen after the run.
- **The fallback is branch 6B of the plan: re-mixed offline**, not recorded. `AudioCapture` reads clips and
  evaluates the volume/pan keyframes with the game's own `FrameMath` on the main thread;
  `OfflineAudioMixer` mixes on the encoder thread. DSP effects are not reproduced, and the window
  says so before rendering. The pan law is an approximation, flagged in the mixer's header.
  `AudioRenderer` (branch 6A) was not tried: it needed an IL2CPP spike the author chose to skip.
- **A format is a container plus a codec in the window, one flat definition underneath**, keyed by
  a stable id (`local.json` keeps it; the first build's seven ids still resolve). A format with sound
  is offered only if its AUDIO encoder exists too. GIF goes through a lossless temp file and a
  separate palette pass - computing the palette in the same pass buffers every raw frame. Sound-only
  formats skip the camera and the session entirely.
- **AV1 on NVENC is constant QP**, never `-cq`: measured on ffmpeg 8.0, `-rc vbr -cq` made a stream
  the libaom decoder rejects, and lossless AV1 is refused by the GPU.
- **Errors never escape as exceptions.** The probe ends in a status, the run in `false` plus a
  `Failed` progress; `PostLateTick` catches and cancels. A started process is always killed and
  disposed (`FfmpegProcess.Run`, `FfmpegEncoder.Abort`).
- **`local.json`** (`Services.Shared`'s `LocalSettingsService`) holds the manual ffmpeg path
  (`ffmpeg` section) and the last parameters (`video-export` section, range excluded). It is
  machine-local, not an SDK model, never part of a profile.
- **`recordings/` outlives the level** and is a profile-transfer category (`Recordings`, off by
  default). `.tmp/` is swept at the start of every export.

The design behind the run order, stepping, capture, sound and process start: `Docs/Architecture/VIDEO_EXPORT.md`.
