# Video export - render a level to a video file from the editor

**Goal**: an author presses **Export Video...** in the in-game level editor, picks a preset and a
destination, and gets a video file (or a numbered image sequence plus a WAV) of the open level,
rendered offline at a fixed step - frame-exact, independent of how fast the machine is, and without
ffmpeg or any other encoder shipped inside the build.

## Context

### What the author asked for, and what was decided in conversation

- **For authors, not players.** The surface is the level editor, like an export in a video editor.
  There is no player-run replay and no export from the result screen.
- **The avatar is absent by default; the reflex bot is an option** (a toggle, default off). A player
  replay would need input recording, which does not exist - out of scope.
- **No ffmpeg inside the build.** Encoding goes through a *backend*; the backends considered, and
  which one v1 takes, are the "Variants" section below. The chosen v1 is **Variant B**: an image
  sequence that works everywhere, plus an ffmpeg the author already has on their machine.
- **Desktop first.** v1 is offered where `FileSystemService.CanUseRawPaths` is true (Windows, macOS,
  Linux, the Unity Editor) - the same gate `ABFolderService` uses. Mobile becomes cheap only with the
  native backends (Variants C/D), which are later plans.

### Facts from the code that shape the design

- **Fixed-step simulation is already proven.** `Services.Game.Tests`' `BotCorpusTests` drives whole
  levels with `Time.captureDeltaTime`; `PlayerService.ProcessTime` (`Assets/Code/Services/Root/Services/PlayerService.cs`, ~L611) is the only simulation reader of `Time.deltaTime`, which honours
  `captureDeltaTime`. Nothing reads `captureDeltaTime` directly.
- **An `AudioSource` does not follow `captureDeltaTime`** (`BotCorpusTests.cs` ~L272). The engine's
  live audio output therefore cannot be recorded as-is; audio is produced separately (Phase 4).
- **`System.Diagnostics.Process` does not work in an IL2CPP player** under this project's
  `NET_Standard_2_0` profile - measured and recorded in `Assets/Code/Core/Utils/PathUtils.cs`
  (~L270-290). An ffmpeg backend must spawn the process through P/Invoke (Phase 3), never through
  `Process`, **including in the Unity Editor** (same code path as the build, as `PathUtils` does).
- **The editor never applies the level camera to the real camera.** `EditorCameraService` is a free
  camera; the level camera is only an overlay (`InframeCameraRectService`). `GameCameraService`
  (`Assets/Code/Services/Game/Services/GameCameraService.cs`) is the reference for applying it:
  `LevelFrameState.FrameInstances.CameraTransform.ApplyTo(camera, setAspect: true)` and the
  background from `LevelFrameState.FrameBackground`.
- **The UI is composited onto every camera** by `OverlayUICompositeFeature`
  (`Assets/Code/Shared/Rendering/OverlayUICompositeFeature.cs`, `AfterRendering`). An export camera
  must be excluded from it, or the editor UI ends up in the video.
- **Editor overlays are real inframe objects** (gizmos, grid, selection, camera rect, reflex debug).
  They answer `BaseInframeService.Hidden`; most answer `_preview.IsActive` from
  `EditorPreviewModeService`. `InframeCameraRectService` deliberately stays visible in preview mode,
  so export needs its own "hide" that also covers it.
- **`WorldCoverService` disables only the injected main `Camera`** while a `covers-world` element is
  displayed. A separate export camera is unaffected, so the export window can be `covers-world` and
  the main camera stops costing GPU for the duration.
- **Editor sessions decode audio to PCM** (`Assets/Code/Core/Utils/AudioLoadPlanner.cs`), so
  `AudioClip.GetData` works for every level track while the editor is open.
- **The project is Gamma colour space with a pass-through colour path** (root `CLAUDE.md`,
  `Docs/Issues/COLOR_SPACE_HISTORY.md`): the bytes read back from an `R8G8B8A8_UNorm` target are the
  authored colours. Any RGB-to-YUV step must be tagged BT.709 explicitly, or players show shifted
  colours.
- **Adding a field to `UserSettings.GameEditor` is a model generation bump** (Rule 11,
  `.claude/rules/sdk-format.md`). v1 therefore persists **nothing**: the dialog remembers its values
  for the app session only (a field on the service). Persistence is Phase 8, optional.

## Variants - encoder backends

Recorded in full because the choice is expected to be revisited platform by platform. One interface
(`IVideoBackend`, Phase 1) sits in front of all of them; each declares what it can do and the dialog
offers only that.

### What Unity itself offers

Nothing usable. `UnityEditor.Media.MediaEncoder` and the Recorder package (`com.unity.recorder` is in
`Packages/manifest.json`, unused by code) are Editor-only. Unity 6 has no runtime video encoder.

### Native backends - the OS's own encoder, zero bytes in the build

| Platform | API | Video | Audio | Alpha | Reached from Unity through |
|---|---|---|---|---|---|
| Windows | Media Foundation, `IMFSinkWriter` | H.264 always (MS software + NVENC/AMF/QSV hardware MFTs); HEVC only with the HEVC Video Extension installed; AV1 on RTX 40 / RDNA3 / Arc | AAC | no | COM interop from C# (works under IL2CPP), or a small C++ DLL |
| macOS | AVFoundation `AVAssetWriter` + VideoToolbox | H.264, HEVC, ProRes 422 / 4444 | AAC, PCM | HEVC-with-alpha, ProRes 4444 | Objective-C/Swift `.bundle` |
| iOS | same | H.264, HEVC; ProRes on Pro devices only | AAC | HEVC-with-alpha | Objective-C/Swift, static |
| Android | `MediaCodec` + `MediaMuxer` | H.264 guaranteed by the CDD; HEVC/VP9 common; AV1 on recent flagships | AAC guaranteed | no | Kotlin/JNI in `Specifics.Android`; can render straight into the encoder's input `Surface` (no readback) |
| Linux | none standard | VA-API / NVENC directly (per-vendor code), or the system's GStreamer | - | - | `dlopen` / process |

- The OS vendor holds the H.264/HEVC patent licences; bundling a software H.264 encoder would make
  them this project's problem.
- Hardware encoding: export is bounded by simulation and readback, not by the encoder.
- Cost: three native codebases (C++/COM, Objective-C, Kotlin), each with its own driver bugs, and
  each new `Specifics.*` assembly is an `.asmdef` only the author creates (Rule 5).
- Windows "N" editions ship without Media Foundation until the Media Feature Pack is installed; the
  backend must report itself unavailable there, not fail mid-render.

### Bundled royalty-free libraries (no ffmpeg)

| Library | Codec | Licence / patents | Notes |
|---|---|---|---|
| Image sequence (PNG) | - | none: `ImageConversion.EncodeArrayToPNG` | Works on every platform, lossless, carries alpha; Premiere and DaVinci import numbered sequences natively. A real deliverable for an author, not a stub |
| libvpx | VP8 / VP9 (+ alpha) | BSD, royalty-free | VP9 encodes slowly; WebM via libwebm (BSD) |
| SVT-AV1 | AV1 | BSD + AOM patent licence | fast, good quality; editors still import AV1 poorly |
| openh264 (Cisco) | H.264 | source BSD, but the patent cover applies only to Cisco's binary **downloaded at runtime** | Firefox's arrangement; baseline-profile quality is weak |
| libopus / WAV | audio | BSD / none | AAC has no clean library (fdk-aac's licence is unclear) |

Every library route also needs a muxer (minimp4, CC0; or libwebm).

### External ffmpeg - found on the author's machine, never shipped

Everything unlocks (x264, x265, ProRes, NVENC/AMF/QSV/VideoToolbox, any container); talking to it
only through a process and a pipe keeps its licence out of the build. On Linux this is realistically
the main path - the audience there almost always has it installed.

### The four scopes considered for v1

- **A** - image sequence + WAV only. Everywhere, no native code; the video is assembled in an editor.
- **B** - A + external ffmpeg. **Chosen.** No native encoder code; every desktop OS gets MP4 / MOV /
  WebM once the author installs ffmpeg.
- **C** - A + native Windows (Media Foundation); the others later.
- **D** - A + every native backend at once.

Native backends are later plans, one per platform, each adding one `IVideoBackend` without touching
the rest.

## Architecture

```
VideoExportView (modal, covers-world)
      |
VideoExportService  - validates, picks the destination, owns the busy slot, runs one job
      |-- VideoExportSession   - captures + restores every piece of editor state it touches,
      |                          steps the level one output frame per engine frame
      |-- VideoFrameCapture    - export camera, render targets, AsyncGPUReadback, buffer pool
      |-- AudioCapture         - produces one WAV for the exported range (Phase 4 decides how)
      |-- encoder thread       - drains the frame queue into the backend
      `-- IVideoBackend
            |-- ImageSequenceBackend     (Phase 2, every platform)
            `-- FfmpegBackend            (Phase 3, desktop, needs NativeProcess)
```

- **Time**: output frame `k` (0-based) shows level time `t_k = T0 + k / outFps`, where
  `T0 = FrameUtils.ToTime(startFrame, levelFps)` and the end is
  `T1 = FrameUtils.ToTime(endBoundary, levelFps)`; the frame count is
  `N = ceil((T1 - T0) * outFps - 1e-6)`. The output framerate is independent of the level's
  `Settings.Fps` (that one is not a rendering rate).
- **Stepping**: `Time.captureDeltaTime = 1f / outFps`, `PlayData.speedModifier = 1`,
  `PlayData.playLevel = true`, loop range off. At the end of every engine frame
  (`IPostLateTickable`) the session writes `PlayData.timeLevel = t_(k+1) - Time.captureDeltaTime`, so
  the next `PlayerService.Tick` lands on `t_(k+1)` exactly, instead of accumulating float error over
  a long level.
- **Pre-roll**: rendering starts `min(PrerollSeconds, T0)` before `T0` without capturing, so effect
  graphs and the bot already have history when the first captured frame is drawn. Default 2 s.
- **Audio is always a WAV first** (temp dir, 48 kHz, stereo, 32-bit float). A backend receives it at
  `Finish`. The ffmpeg backend therefore runs in two passes: pass 1 pipes the video into a temporary
  video-only file, pass 2 muxes it with the WAV (`-c:v copy`). That keeps the audio source (Phase 4)
  independent of the backend.
- **Backpressure**: at most `MaxFramesInFlight = 8` frames between "readback requested" and "backend
  finished writing". When the limit is reached, the session blocks the main thread
  (`AsyncGPUReadback.WaitAllRequests()`, then waiting on the queue) instead of pausing the
  simulation - a pause would advance the avatar's inframe clock and break the bot's determinism.

## Files

**Created** - all in `Services.GameEditor`, so no new assembly is needed for v1:

- `Assets/Code/Services/GameEditor/VideoExport/Models/VideoExportSettings.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Models/VideoExportRange.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Models/VideoExportTimeline.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Models/VideoPreset.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Models/VideoExportProgress.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Backends/IVideoBackend.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Backends/ImageSequenceBackend.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Backends/Ffmpeg/FfmpegLocator.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Backends/Ffmpeg/FfmpegEncoderList.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Backends/Ffmpeg/FfmpegArguments.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Backends/Ffmpeg/FfmpegBackend.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Native/NativeProcess.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Native/NativeProcess.Windows.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Native/NativeProcess.Posix.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Audio/WavWriter.cs`
- `Assets/Code/Services/GameEditor/VideoExport/Audio/AudioCapture.cs` (plus `OfflineAudioMixer.cs`
  if Phase 4 takes branch 4B)
- `Assets/Code/Services/GameEditor/VideoExport/VideoFrameCapture.cs`
- `Assets/Code/Services/GameEditor/VideoExport/VideoExportSession.cs`
- `Assets/Code/Services/GameEditor/VideoExport/VideoExportService.cs`
- `Assets/Code/Services/GameEditor/VideoExport/CLAUDE.md`
- `Assets/Code/Services/GameEditor/ViewsUnmanaged/VideoExportView.cs`
- `Assets/Code/Services/GameEditor/Tests/VideoExportTimelineTests.cs`,
  `WavWriterTests.cs`, `FfmpegArgumentsTests.cs`, `FfmpegEncoderListTests.cs`
  (plus `OfflineAudioMixerTests.cs` under 4B)
- `DocsPublic/<lang>/docs/<editor section>/video-export.md` for every language folder DocsPublic has

**Modified**:

- `Assets/Code/Shared/Rendering/OverlayUICompositeFeature.cs` - a camera exclusion
- `Assets/Code/Services/GameEditor/Services/EditorPreviewModeService.cs` - an export hold
- every `BaseInframeService` subclass in `Assets/Code/Services/GameEditor/Services/` that overrides
  `Hidden`, plus `InframeCameraRectService` and `ReflexDebugOverlayService`
- `Assets/Code/Services/GameEditor/Services/EditorAvatarService.cs` - an export override
- `Assets/Code/Services/Root/Services/PlayerService.cs` - `ApplySeed(int)`
- `Assets/Code/Services/GameEditor/EditorScope.cs` - registrations
- `Assets/Code/Services/GameEditor/Views/EditorView.cs` - the command, adopting the view
- `Assets/Code/Services/GameEditor/Models/Search/EditorCommandIds.cs` - `ExportVideo`
- `Assets/Code/Services/GameEditor/ViewsUnmanaged/LevelDangerousView.cs` - the button
- `Assets/UI Toolkit/UXML/Editor/EditorScreen.uxml`, `LevelSettingsScreen.uxml`, and the editor
  `.uss` that `.claude/rules/ui-toolkit.md` names
- `DocsPublic/game/<lang>.yaml` (every language) - the new strings
- `Assets/Code/Services/GameEditor/CLAUDE.md` - one row in the folder index

## Steps

Read before starting: root `CLAUDE.md`, `Assets/Code/Services/GameEditor/CLAUDE.md`,
`Assets/Code/Services/GameEditor/Services/CLAUDE.md`, `.claude/rules/tests.md`,
`.claude/rules/ui-toolkit.md`, `Assets/Addressables/CLAUDE.md`. Every test carries the three
attributes (Rule 8); `Services.GameEditor.Tests` already has its `Metadata.cs`.

### Phase 1 - models and the pure core

1. **`VideoExportRange`** - `enum : byte { WholeLevel = 0, LoopRange = 1, Custom = 2 }`.
2. **`VideoExportSettings`** - a `struct` with public fields:
   `int Width = 1920`, `int Height = 1080`, `int Fps = 60`, `VideoExportRange Range = WholeLevel`,
   `int StartFrame`, `int EndBoundary` (level frames, used when `Custom`), `int Seed`
   (`LevelRules.NullSeed` = "resolve as the editor does"), `bool Bot = false`,
   `bool PostProcessing = true`, `bool Effects = true`, `bool Audio = true`,
   `float PrerollSeconds = 2f`, `string BackendId`, `string PresetId`,
   `VideoQuality Quality = High` (`enum : byte { Draft, Standard, High, Lossless }`),
   `bool FullChroma = false`.
   Add `static VideoExportSettings Default`. Validation (`bool TryValidate(out string errorKey)`):
   width and height even and within 16-7680, fps 1-240, preroll 0-10, and `StartFrame < EndBoundary`
   when `Custom`.
3. **`VideoExportTimeline`** - a `readonly struct` built from `(startFrame, endBoundary, levelFps,
   outFps, prerollSeconds)`. Members: `double StartTime` (T0), `double EndTime` (T1),
   `int FrameCount` (N, formula in Architecture), `double PrerollTime`
   (`min(prerollSeconds, T0 - FrameUtils.ToTime(FrameRules.MinFrame, levelFps))`, i.e. never before
   the timeline's own start), `int PrerollFrames = (int)ceil(PrerollTime * outFps)`,
   `double TimeOf(int k)` (valid for `k` in `[-PrerollFrames, FrameCount]`),
   `double Seconds => EndTime - StartTime`. Double internally; `float` only where written into
   `PlayData`.
4. **`VideoPreset`** - a `readonly struct`: `string Id`, `string NameKey` (localization),
   `string Extension` (without the dot, `""` for a sequence), `bool IsSequence`, `bool SupportsAlpha`
   (false everywhere in v1), `bool SupportsFullChroma`. Presets are declared by each backend
   (Phase 2/3), not centrally.
5. **`VideoExportProgress`** - `readonly struct`: `Stage` (`enum : byte { Preparing, Preroll,
   Rendering, Encoding, Muxing, Done, Failed, Cancelled }`), `int Frame`, `int FrameCount`,
   `double ElapsedSeconds`, `string ErrorText`.
6. **`IVideoBackend`** (`IDisposable`):
   ```csharp
   string Id { get; }
   string NameKey { get; }
   bool IsAvailable { get; }                 // cheap; may probe once and cache
   IReadOnlyList<VideoPreset> Presets { get; }
   bool Begin(in VideoExportJob job, out string error);   // main thread
   void WriteFrame(byte[] rgba, int index);  // encoder thread; rgba is bottom-up, Width*Height*4
   bool Finish(string wavPathOrNull, IProgress<VideoExportProgress> progress, out string error); // encoder thread
   void Abort();                             // any thread; kills processes, deletes partial output
   ```
   `VideoExportJob` (same file): `VideoExportSettings Settings`, `VideoPreset Preset`,
   `string OutputPath` (a file for a video, a folder for a sequence), `string TempFolder`,
   `int FrameCount`.
7. **`WavWriter`** - writes a RIFF/WAVE `IEEE_FLOAT` (format tag 3) stereo file incrementally:
   `Open(path, sampleRate, channels)`, `Write(ReadOnlySpan<float> interleaved)`, `Close()` (patches
   the two size fields). Pure `System.IO`, no Unity types.
8. **Tests** (`Services.GameEditor.Tests`, `Easy`/`VeryEasy`):
   - `VideoExportTimelineTests`: whole level at 60 level fps / 60 out fps gives
     `FrameCount == FrameDuration`; 60 level fps / 30 out fps halves it (rounded up); a custom range
     starting at frame 1 has `PrerollTime == 0`; `TimeOf(0) == StartTime`; the last frame is `< EndTime`.
   - `WavWriterTests`: the header of a written file parses back (sizes, format tag 3, 48000 Hz,
     2 channels) and the sample count matches what was written.

### Phase 2 - the render path and the image sequence (first thing that produces output)

9. **`OverlayUICompositeFeature`**: add `public static Camera ExcludedCamera;` with a doc comment,
   and at the top of its per-camera pass enqueue (`AddRenderPasses` or equivalent - read the file)
   return early when `renderingData.cameraData.camera == ExcludedCamera`. Reset it where the file
   resets its other statics.
10. **`EditorPreviewModeService`**: add `public bool IsExporting { get; private set; }`,
    `public void SetExporting(bool on)` (fires `Changed`), and `public bool OverlaysHidden =>
    IsActive || IsExporting`. `Dispose` also clears `IsExporting`.
11. Grep `Assets/Code/Services/GameEditor/Services/` for `Hidden =>`. Every override answering
    `_preview.IsActive` switches to `_preview.OverlaysHidden`. `InframeCameraRectService` and
    `ReflexDebugOverlayService` get (or extend) `Hidden` to include `_preview.IsExporting`, injecting
    `EditorPreviewModeService` if they do not already have it. `EditorCameraService` is **not**
    touched (see the header of `EditorPreviewModeService`).
12. **`EditorAvatarService`**: add `public BotKind? ExportOverride { get; set; }`. While set:
    `ActiveBot` returns it, and the avatar exists if and only if the override is not `BotKind.None`
    (create or destroy through the same path the `editor-player-active` toggle uses). Clearing it
    restores the author's own toggle state. Touch ownership follows the existing
    `RefreshTouchOwnership` rules unchanged.
13. **`PlayerService.ApplySeed(int seed)`**: re-resolves the level's seed with `seed` as the
    highest-priority override - the same block `ResumeExistingLevel` runs (~L374). Expose the
    resolved value through the existing `CurrentSeed`.
14. **`VideoFrameCapture`** (`IDisposable`):
    - `Begin(int width, int height, int msaa, bool postProcessing)`: creates a `GameObject`
      "BH Video Export Camera" with a `Camera` and a `UniversalAdditionalCameraData`, copying from
      the injected main `Camera`: `orthographic`, `cullingMask`, `nearClipPlane`, `farClipPlane`,
      `clearFlags = SolidColor`, and from its additional data `volumeLayerMask`,
      `antialiasing`/`antialiasingQuality`. Sets `renderPostProcessing = postProcessing`,
      `depth = main.depth - 1`. Creates `_target = new RenderTexture(width, height, 24,
      GraphicsFormat.R8G8B8A8_UNorm) { antiAliasing = msaa }` and `_resolved` of the same size with
      no MSAA and no depth. Sets `camera.targetTexture = _target` and
      `OverlayUICompositeFeature.ExcludedCamera = camera`. Subscribes
      `RenderPipelineManager.endCameraRendering`.
    - `Apply(in LevelFrameState frame)` (called by the session every frame before rendering):
      `frame.FrameInstances.CameraTransform.ApplyTo(camera, setAspect: true)`, then
      `camera.aspect = cameraTransform.Aspect` and
      `camera.rect = CameraMath.CalculateTargetRect(width / (float)height, cameraTransform.Aspect, 1f)`
      (check the third parameter's meaning in `CameraMath.cs` ~L158; pass the value that means "no
      extra zoom"). `backgroundColor` = `FrameBackground` as `GameCameraService` converts it. Then
      clears the whole `_target` to opaque black (`Graphics.SetRenderTarget(_target);
      GL.Clear(true, true, Color.black)`) so the letterbox bars are black - the camera clears only
      its own rect.
    - `Capture(int index)` arms one capture for the next render of this camera. In
      `endCameraRendering` for this camera, when armed: `cmd.Blit(_target, _resolved)` through a
      `CommandBuffer` executed on the callback's `ScriptableRenderContext`, then
      `AsyncGPUReadback.Request(_resolved, 0, TextureFormat.RGBA32, OnReadback)` carrying the index.
    - `OnReadback`: on `request.hasError`, record a failure; otherwise copy `GetData<byte>()` into a
      pooled `byte[]` (pool size `MaxFramesInFlight + 2`, allocated once per export) and enqueue
      `(index, buffer)` for the encoder thread. Frames must reach the backend **in index order**:
      keep a small reorder buffer keyed by index.
    - `InFlight` = requested but not yet returned by the backend. `Dispose` destroys the camera and
      both textures, clears `ExcludedCamera` when it is this camera, and unsubscribes.
15. **`VideoExportSession`** (`IPostLateTickable`, created per export, disposed after):
    - `Begin(settings, timeline)` captures, in this order, everything it will change, and restores
      them in reverse in `Dispose` (every path, including exceptions and cancel):
      `Time.captureDeltaTime`, `Application.targetFrameRate`, `QualitySettings.vSyncCount`,
      `Application.runInBackground`, `UnityEngine.Random.state`; `PlayData.timeLevel`, `playLevel`,
      `speedModifier`, `loopRangeActive`; `LevelPlayer.AudioMuted`, `GameVolume`,
      `PostProcessingActive`, `EffectsActive`; `PlayerService.CurrentSeed`;
      `EditorAvatarService.ExportOverride`; `EditorPreviewModeService.IsExporting`.
    - Then sets: `runInBackground = true`, `targetFrameRate = -1`, `vSyncCount = 0`,
      `Random.InitState(resolvedSeed)`, `ApplySeed(settings.Seed)` when it is not `NullSeed`,
      `speedModifier = 1`, `loopRangeActive = false`, `AudioMuted = !settings.Audio || <Phase 4 says>`,
      `PostProcessingActive = settings.PostProcessing`, `EffectsActive = settings.Effects`,
      `ExportOverride = settings.Bot ? BotKind.Reflex : BotKind.None`, `SetExporting(true)`,
      `captureDeltaTime = 1f / settings.Fps`, and seeks: `PlayerService.SeekFrame` to the level frame
      containing `TimeOf(-PrerollFrames)`, then `timeLevel = (float)(TimeOf(-PrerollFrames) -
      captureDeltaTime)`, `playLevel = true`.
    - Before the first captured frame, **three warm-up engine frames** are spent at the first
      pre-roll time (write the same `timeLevel` again each frame) so resources, the avatar and the
      effect graphs settle. These frames are neither captured nor counted.
    - `PostLateTick`: if `k >= 0`, the frame just rendered was `k` - call `capture.Capture(k)`
      **before** this frame renders. (VContainer's `PostLateTick` runs after `LateUpdate` and before
      rendering; confirm this in `VContainer`'s `PlayerLoopHelper` and write down what was found in
      the session's header comment.) Then `capture.Apply(player.LevelFrameState)` for the render of
      this frame. Then advance `k`; if `k == FrameCount`, stop stepping and report done; otherwise
      block while `capture.InFlight >= MaxFramesInFlight`, then write
      `timeLevel = (float)(TimeOf(k) - captureDeltaTime)`.
    - The exact order of simulate, apply, capture and render within one engine frame must be
      verified with the frame-index overlay in Verification step V2 - **if frame `k` does not show
      level frame `ToFrame(TimeOf(k))`, stop and report; do not add an offset by trial**.
16. **`ImageSequenceBackend`** (`Id = "sequence"`, one preset `sequence_png`, always available):
    - `Begin`: `OutputPath` is the picked folder; creates
      `<folder>/<level name>_<yyyyMMdd-HHmmss>/`, rejecting an existing one.
    - `WriteFrame`: `ImageConversion.EncodeArrayToPNG(rgba, GraphicsFormat.R8G8B8A8_UNorm,
      (uint)w, (uint)h)` (documented as thread-safe) and writes `frame_{index+1:D6}.png` (width
      grows past 6 digits only when `FrameCount >= 1_000_000`). Encoding runs on
      `min(4, SystemInfo.processorCount - 1)` worker threads; order does not matter because each
      file is named.
    - `Finish`: moves the WAV into the folder as `audio.wav` when there is one, and writes
      `export.txt` (level name, fps, frame count, start frame, seed, a UTC timestamp) so the sequence
      can be re-imported at the right rate.
    - `Abort`: deletes the folder it created.
17. **`VideoExportService`** (`IDisposable`, registered in `EditorScope`):
    - `IReadOnlyList<IVideoBackend> Backends` (sequence first, then ffmpeg).
    - `VideoExportSettings LastSettings` - session memory only.
    - `IObservable<VideoExportProgress> Progress`, `bool IsRunning`.
    - `UniTask<bool> RunAsync(VideoExportSettings, CancellationToken)`:
      1. `_busy.TryEnter(out var slot)` or return false (Conventions: every write takes the slot).
      2. Validate settings; resolve the range (`WholeLevel` = `[FrameRules.MinFrame,
         FrameRules.EndBoundaryOf(FrameDuration))`; `LoopRange` = `PlayData.loopStartFrame/
         loopEndFrame` captured **before** the session turns the loop off; `Custom` = the fields).
      3. Pick the destination: a sequence uses `FileSystemService.PickFolderAsync`, a video uses
         `SaveFileAsync(title, "<level name>.<ext>", ext)`. Cancelled pick = return false, nothing
         written.
      4. Temp folder: `Path.Combine(Application.temporaryCachePath, "video-export", Guid)`.
      5. Start the encoder thread (a dedicated `Thread`, `IsBackground = true`), `backend.Begin`,
         start `AudioCapture`, start the session, and await completion; report progress every engine
         frame.
      6. On done: stop audio (WAV closed), `backend.Finish(wav)` on the encoder thread, then delete
         the temp folder. On cancel or failure: `backend.Abort()`, delete the temp folder, restore
         (session `Dispose`), and report through `UserLogger` with the error text.
    - `Dispose` cancels a running export.
18. **`VideoExportView`** (`ViewsUnmanaged`, registered as `"video-export-view"`, the
    `GeneratorsView` pattern: `Open()`, Esc through `_keybindings.SubscribeCancelWindow`, adopted by
    `EditorView` with `AddChild`). UXML in `EditorScreen.uxml` next to `generators-view`, classes
    `safe-area-bleed covers-world`. Controls:
    - backend + preset dropdown (only available backends; an unavailable ffmpeg shows one
      explanatory line with the path searched and a link to the docs page);
    - resolution: presets 1280x720, 1920x1080, 2560x1440, 3840x2160 plus custom W x H;
    - fps: 24, 30, 50, 60, 120 plus custom;
    - range: whole level / loop range (disabled while no loop range is active) / custom start and
      end frame;
    - quality (Draft / Standard / High / Lossless; hidden for a sequence), full chroma (only when the
      preset supports it);
    - seed (integer field, empty = level's own resolution), bot (toggle, off), post-processing (on),
      effects (on), audio (on), pre-roll seconds;
    - Export / Cancel. While running: a progress bar, "frame k / N", elapsed time, an estimate, and a
      live preview (`style.backgroundImage` = the capture's `_resolved` texture, refreshed at most
      every 10th frame). After a success: "Show in folder" when `FileSystemService.CanRevealFolder`.
    - The window claims editor shortcuts the way `GeneratorsView` does (read how it does, mirror it),
      so Space or Delete cannot reach the level mid-export.
19. **Command and button**: `EditorCommandIds.ExportVideo = "cmd_editor_export-video"`, registered in
    `EditorView.RegisterCommands()` with category `Level`, no shortcut, `canExecute:
    () => _gameData.ValidLevel && _fileSystem.CanUseRawPaths && !_export.IsRunning`. A button
    `video-export` in `LevelDangerousView`, beside the package export, wrapped in `BusyButtonView`
    with the same availability predicate; it opens the view.
20. **Strings**: every new key into every `DocsPublic/game/<lang>.yaml`, then the
    `localization-sync` skill (Import). Keys follow the existing `cmd_editor_*` and view naming.

### Phase 3 - ffmpeg backend

21. **`NativeProcess`** - the process launcher `PathUtils` says `System.Diagnostics.Process` cannot
    be:
    ```csharp
    public sealed class NativeProcess : IDisposable
    {
        public static NativeProcess Start(string exe, IReadOnlyList<string> args,
            bool pipeStdin, string stdoutFile, string stderrFile);
        public Stream StandardInput { get; }   // null unless pipeStdin
        public bool WaitForExit(int milliseconds);
        public int ExitCode { get; }
        public void Kill();
    }
    ```
    - **Windows** (`NativeProcess.Windows.cs`, `#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN`):
      `kernel32` `CreatePipe` (inheritable read end, `SetHandleInformation` clearing inherit on the
      write end), `CreateFileW` for the two log files (inheritable), `CreateProcessW` with
      `STARTF_USESTDHANDLES` and `CREATE_NO_WINDOW`, the command line quoted per the
      `CommandLineToArgvW` rules (backslashes before a quote doubled); stdin written through
      `new FileStream(new SafeFileHandle(write, true), FileAccess.Write)`; `WaitForSingleObject`,
      `GetExitCodeProcess`, `TerminateProcess`.
    - **macOS / Linux** (`NativeProcess.Posix.cs`, `#if UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX
      || UNITY_EDITOR_OSX || UNITY_EDITOR_LINUX`): `pipe`, `open` for the logs,
      `posix_spawn_file_actions_adddup2` for fds 0/1/2, `posix_spawnp`, `write`, `waitpid`, `kill`.
      Library name: `"libc"` on macOS (resolved through `/usr/lib/libSystem.B.dylib`) and
      `"libc.so.6"` on Linux - two `const string`s selected by the same `#if`.
    - `SIGPIPE`: on POSIX, writing to a pipe whose reader died raises it. Ignore it for the
      process's lifetime (`signal(SIGPIPE, SIG_IGN)` once) and treat `EPIPE` as "ffmpeg exited".
    - **Spike gate**: before anything else in Phase 3, the author builds a Windows IL2CPP player
      containing a temporary debug command that runs `ffmpeg -version` through `NativeProcess` and
      logs the exit code and the first line of stdout. If that fails, **stop this phase and record
      why in this plan** - do not fall back to `System.Diagnostics.Process`.
22. **`FfmpegLocator`** - `bool TryFind(out string path, out IReadOnlyList<string> searched)`, in
    this order: the environment variable `BH_FFMPEG`; `<Application.persistentDataPath>/tools/ffmpeg[.exe]`;
    every `PATH` entry; then fixed places, because a GUI app on macOS does not inherit the shell's
    `PATH`: Windows `%LOCALAPPDATA%\Microsoft\WinGet\Links\ffmpeg.exe`, `C:\ffmpeg\bin\ffmpeg.exe`,
    `%ProgramFiles%\ffmpeg\bin\ffmpeg.exe`; macOS `/opt/homebrew/bin/ffmpeg`,
    `/usr/local/bin/ffmpeg`; Linux `/usr/bin/ffmpeg`, `/usr/local/bin/ffmpeg`, `/snap/bin/ffmpeg`.
    The result is cached for the app session; the view has a "Search again" button.
23. **`FfmpegEncoderList`** - runs `ffmpeg -hide_banner -encoders` once (stdout to a temp file) and
    parses the encoder names (lines of the form ` V....D libx264 ...`: the second whitespace token
    after the six flag characters). Pure `Parse(string text) -> HashSet<string>`, tested against a
    captured sample kept inside the test file as a string.
24. **`FfmpegArguments`** - pure. `IReadOnlyList<string> BuildVideoPass(in VideoExportJob job,
    string encoder, string tempVideoPath)` and `BuildMuxPass(string tempVideoPath, string wav,
    in VideoExportJob job)`. The input is always:
    `-hide_banner -loglevel error -y -f rawvideo -pix_fmt rgba -s {W}x{H} -framerate {fps} -i pipe:0`,
    then `-vf vflip,scale=out_color_matrix=bt709:out_range=tv,format={pixfmt}` and
    `-colorspace bt709 -color_primaries bt709 -color_trc bt709 -color_range tv`
    (ProRes and FFV1: full range, `out_range=pc`, `-color_range pc`, since editors expect it there).
    The vflip is because a readback is bottom-up; V3 checks it.
    Presets, each picking the first encoder present in `FfmpegEncoderList`:

    | Preset id | Container | Encoders, in order | Quality mapping (Draft / Standard / High / Lossless) | pix_fmt (full chroma) |
    |---|---|---|---|---|
    | `h264_mp4` | mp4 | `h264_nvenc`, `h264_amf`, `h264_qsv`, `h264_videotoolbox`, `libx264`, `h264_mf`, `libopenh264` | libx264 `-crf 28/22/16/0 -preset veryfast/medium/slow/slow`; nvenc `-cq 32/26/19/0 -preset p4/p5/p7/p7`; others bitrate `8M/16M/40M/100M` | yuv420p (yuv444p: libx264 and nvenc only) |
    | `hevc_mp4` | mp4, `-tag:v hvc1` | `hevc_nvenc`, `hevc_amf`, `hevc_qsv`, `hevc_videotoolbox`, `libx265` | libx265 `-crf 30/24/18/0`; hw same as H.264 | yuv420p (yuv444p: libx265, nvenc) |
    | `prores_mov` | mov | `prores_ks`, `prores_videotoolbox` | `-profile:v 0/2/3/3` (Proxy/Standard/HQ/HQ) | yuv422p10le (yuv444p10le with `-profile:v 4`) |
    | `vp9_webm` | webm | `libvpx-vp9` | `-crf 40/32/24/0 -b:v 0 -row-mt 1` (`-lossless 1` for Lossless) | yuv420p (yuv444p) |
    | `av1_mp4` | mp4 | `av1_nvenc`, `av1_amf`, `av1_qsv`, `libsvtav1`, `libaom-av1` | libsvtav1 `-crf 40/32/24/0 -preset 10/8/6/6`; hw `-cq` as H.264 | yuv420p |
    | `ffv1_mkv` | mkv | `ffv1` | always lossless, `-level 3` | yuv444p |

    A preset is offered only when one of its encoders exists. Mux pass audio: AAC `-b:a 320k` for
    mp4, `pcm_s16le` for mov, `libopus -b:a 256k` for webm, `flac` for mkv; always `-c:v copy
    -shortest -movflags +faststart` (the last one mp4/mov only).
25. **`FfmpegBackend`** (`Id = "ffmpeg"`): `IsAvailable` = locator found it and at least one preset
    resolved. `Begin` spawns pass 1 with `pipeStdin`; `WriteFrame` writes the buffer to
    `StandardInput` (the frame order guarantee is the capture's); `Finish` closes stdin, waits for
    exit (no timeout while it is still producing output - poll `WaitForExit(500)` and report
    `Encoding`), runs pass 2 when there is a WAV (or renames the temp file into place when there is
    not), and on a non-zero exit returns the last 20 lines of the stderr log as the error. `Abort`
    kills whatever runs and deletes the temp and output files it created.
26. **Tests**: `FfmpegArgumentsTests` (one per preset: the argument list contains the expected
    encoder, pix_fmt, the colour tags, and `vflip`; Lossless maps as the table says),
    `FfmpegEncoderListTests` (the parser against the captured sample, including the header lines it
    must skip).

### Phase 4 - audio (spike first, then one of two branches)

27. **Spike (4A candidate)**: Unity's `AudioRenderer` (`UnityEngine.AudioRenderer.Start()`,
    `GetSampleCountForCaptureFrame()`, `Render(NativeArray<float>)`, `Stop()`) renders the mixer's
    output offline in step with `captureDeltaTime` and would carry every DSP effect of
    `LevelTrackEffects` for free. It passes only if **all four** hold, checked by the author:
    1. it works in a Windows IL2CPP player (not only in the Editor);
    2. `AudioProvider`'s `TrackTimeControl` does not reseek every frame under it (enable its debug
       logging or count reseeks; a steady exported beat on the audio waveform is the check);
    3. the exported WAV, lined up against the level's own song in an audio editor, is off by less
       than one output frame at the start **and** at the end of a level at least three minutes long;
    4. editor interface sounds (`EditorSoundService`) are either absent or silenced during the
       export.
28. **Branch 4A (spike passed)**: `AudioCapture` calls `AudioRenderer.Start()` at session begin,
    and in `PostLateTick` renders `GetSampleCountForCaptureFrame()` samples into a `NativeArray<float>`
    and writes them to the `WavWriter` (only from frame `k = 0` on; pre-roll samples are dropped).
    Session: `AudioMuted = false`, `GameVolume = 1`, and `AudioListener.volume = 1` (captured and
    restored like the rest; `AudioApplier` owns it the rest of the time).
29. **Branch 4B (spike failed)**: `OfflineAudioMixer` - pure C#, reproducing `BuildAudioJob`
    (`Assets/Code/GamePlayer/Jobs/BuildAudioJob.cs` ~L37-69) per output sample: for every
    `LevelTrack` active at time `t`, the local time `OffsetTime + clamp(t - start, 0, localEnd) *
    |Speed|` (reversed when `Speed < 0`, as `AudioProvider.ToClipTime` does), linear interpolation
    between PCM samples (`AudioClip.GetData` from `AudioRegistry.TryGetClip`, resampled to 48 kHz),
    the `Volumes` keyframes through the same `FrameMath` evaluation, times `Volume`, and the stereo
    pan with the pan law Unity uses for `AudioSource.panStereo` (look it up in Unity's documentation
    and cite it in a comment). **DSP effects are not reproduced**: when any exported track has
    `Effects.Active` with a non-null slot, the dialog shows a warning line before export. The session
    keeps `AudioMuted = true`. Tests: `OfflineAudioMixerTests` over synthetic PCM (offset, negative
    speed, a volume keyframe ramp, a span ending mid-export).
30. Record which branch was taken, and why, in `Assets/Code/Services/GameEditor/VideoExport/CLAUDE.md`.

### Phase 5 - documentation

31. `Assets/Code/Services/GameEditor/VideoExport/CLAUDE.md` through the `new-claude-md` skill: the
    stepping contract (the `timeLevel` rewrite, why the simulation is never paused), the state
    restore list, why there is a separate camera, why `NativeProcess` exists, the audio branch taken.
    Register it in the folder index of `Assets/Code/Services/GameEditor/CLAUDE.md`.
32. The public page in every DocsPublic language (read `DocsPublic/CLAUDE.md` first): what export
    produces, every option, how to install ffmpeg per OS (winget / Homebrew / the distribution's
    package), the `BH_FFMPEG` variable and the `tools/` folder, the limitations (no alpha, no player
    replay, no DSP effects under 4B, desktop only).

### Phase 6 and later - not part of executing this plan

Each is its own plan when taken: native Windows backend (Variant C); AVFoundation + MediaCodec
backends and export on mobile (D); a transparent background (needs URP alpha processing, ProRes 4444
/ VP9 alpha / PNG); a headless `--render` launch argument (`LaunchArgsParser`); persisting export
settings in a file of their own (a new domain - not a bump - per Rule 11).

## Verification

Test mode per `Docs/TESTING.md`: Pinpoint for the new tests, then Pinpoint assemblies for
`Services.GameEditor.Tests`, `Shared.Tests` (the composite feature change). Report real numbers.

By hand, by the author, in the Unity Editor first and then in a Windows player build:

- **V1 - nothing leaks into the video.** Open a level in the editor with the grid, gizmos, a
  selection and the preview avatar on; export 5 s as a PNG sequence. No UI, no grid, no gizmos, no
  selection border, no camera-rect ants, no avatar in any frame. With **Bot** on: the avatar is
  present and moving.
- **V2 - frame-exact.** Make a test level of 120 frames at 60 fps whose only object is a text object
  showing a different number in every frame (one keyframe per frame). Export at 60 fps: PNG `n` shows
  `n`. Export at 30 fps: PNG `n` shows `2n - 1`. Any offset is a failed step 15, not something to
  compensate.
- **V3 - orientation and colour.** Put a pure `#FF0000` square in the top-left corner on a `#00FF00`
  background. The PNG shows it top-left and a colour picker reads exactly `255,0,0` / `0,255,0`. The
  H.264 export played in a browser (Chrome) shows it top-left and within ±2 per channel.
- **V4 - letterbox.** A level whose camera aspect is 4:3, exported at 1920x1080: black bars left and
  right, the level undistorted.
- **V5 - restore.** After an export and after a cancelled export: editor playback speed, loop range,
  mute toggle, post-processing toggle, the preview avatar state, the seed shown in the Core tab and
  the frame rate cap are all what they were before.
- **V6 - ffmpeg missing.** Rename ffmpeg away: the dialog offers only the sequence and explains where
  it searched. Kill ffmpeg from the task manager mid-export: the export fails with the stderr tail in
  the message, no partial file left behind, the editor restored.
- **V7 - long level.** A level of three minutes or more at 60 fps to H.264 High: the audio stays in
  sync at the end (clap or kick versus the visual beat), and the editor stays responsive enough to
  cancel.
- **V8 - Premiere / DaVinci.** Import the ProRes export and the PNG sequence with its `audio.wav`;
  both play at the right rate.

## Out of scope

- Mobile export, any native backend, any bundled encoder library.
- Transparent background.
- Recording a player's run, or any export from `Services.Game`.
- A headless / command-line render.
- Persisting export settings between sessions.
- Changing the level format or `UserSettings` in any way (nothing here bumps a generation).
- Real-time capture ("record what I see while I play").
