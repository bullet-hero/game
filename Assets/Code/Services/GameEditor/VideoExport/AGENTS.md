# AGENTS.md - `Assets/Code/Services/GameEditor/VideoExport`

Read `Assets/Code/Services/GameEditor/AGENTS.md` first - it carries the composition root, the folder
map and the assembly-wide conventions. This file is folder-local. The full design is
`Docs/Architecture/VIDEO_EXPORT.md`; the closed plan is `Docs/Plans/VIDEO_EXPORT_PLAN*.md`; what an
author reads is `DocsPublic/<lang>/docs/2_editor/7_reference/18_video-export.md`.

Offline render of the open level, one output frame per engine frame, raw RGBA piped into the author's
own ffmpeg - the only backend, never shipped; missing or older than `FfmpegRules.MinMajor`.`MinMinor`
blocks the export.

## Folder index

| Where | Owns |
|---|---|
| `Native/NativeProcess*` | starting a process at all (P/Invoke, both platform halves) |
| `Ffmpeg/FfmpegProbe` + `FfmpegProbeRunner` | locate, `-version`, `-encoders`, test-encode; cached per APP session |
| `Ffmpeg/FfmpegArguments` | format table (Video, Animated, Sequence, AudioOnly), command lines |
| `Ffmpeg/FfmpegEncoder` | pass 1 (frames -> temp video), pass 2 (mux with the WAV) |
| `VideoFrameCapture` | the export camera, its render target, ordered `AsyncGPUReadback` |
| `VideoExportSession` | taking the editor over and stepping it, everything restored on `Dispose` |
| `Audio/EngineAudioPass` + `ListenerTap` | sound WITH effects, real time, the listener's final mix |
| `Audio/AudioCapture` + `OfflineAudioMixer` | offline re-mix, no effects; always for sound-only |
| `VideoExportService` | one run, start to cleanup; the busy slot; `IPostLateTickable` |
| `RecordingPaths` | `recordings/<level id>/`, the job's `.tmp/<job>/`, default names |

## Invariants and traps (full statements in `VIDEO_EXPORT.md`)

- **No `System.Diagnostics.Process`, in the Editor either** - fails in IL2CPP (`Core/Utils/PathUtils.cs`).
  Under Mono a disposed `FileStream` does NOT close a pipe: stdin goes through `WriteFile` +
  `CloseHandle`; the child inherits exactly three handles (`PROC_THREAD_ATTRIBUTE_HANDLE_LIST`).
- **A listed encoder is not a working one** - every hardware candidate is test-encoded first.
- **Stepping**: `PlayData.timeLevel` = next step's time minus one delta, never accumulated; the
  simulation is never paused for backpressure (the main thread blocks), or the bot sees another run.
  Below `VideoExportSettings.MinSimulationRate`: `SubstepsFor(fps)`, `VideoFrameCapture.Apply(render: false)`.
- **Own camera**, `OverlayUICompositeFeature` `ExcludedCamera`, letterboxed by `camera.rect`; URP half in
  `GamePlayer`'s `ExportCameraUtils` (no URP reference here).
- **Overlays**: `EditorPreviewModeService.IsExporting` -> `OverlaysHidden`; `InframeCameraRectService`
  answers `IsExporting` alone. **Avatar**: `EditorAvatarService.ExportOverride`; warm bot bakes in the
  `Baking` stage between `Begin` and `Release`, a bake without a route fails the export.
- **Engine sound pass** (`EngineAudioPass`, `LevelPlayer.StartAudioClock`, `OnAudioFilterRead`):
  AudioRenderer gave zero samples in IL2CPP (`empty 11237` of `pumped 11237`) - do not go back to it
  without a new measurement. `SoundAfterFrames` off by default; progress in `VideoExportProgress.Sound`.
- **AV1 on NVENC is constant QP**, never `-cq` (libaom rejects the stream).
- **Errors never escape as exceptions**; a started process is always killed and disposed
  (`FfmpegProcess.Run`, `FfmpegEncoder.Abort`).
- **`local.json`** (`LocalSettingsService`, `Services.Shared`): `ffmpeg` + `video-export` sections,
  machine-local, never in a profile. `recordings/` outlives the level, profile category `Recordings`
  (off by default); `.tmp/` swept at every export start.
