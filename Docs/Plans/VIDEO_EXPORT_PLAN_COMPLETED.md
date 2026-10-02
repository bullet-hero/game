# Video export through ffmpeg - render a level to a video file from the editor

## Context

An author presses **Export Video...** in the in-game level editor. A modal window shows whether a
usable ffmpeg is present and the recording parameters; export is **blocked** unless an ffmpeg of at
least `FfmpegRules.MinVersion` (7.0) is found and runs. The level is rendered offline at a fixed step
(frame-exact, machine-speed independent) and piped into the author's own ffmpeg - nothing is shipped
inside the build. Output goes to `recordings/<level id>/` by default, or to a path the author picks.

Decided in conversation:

- **ffmpeg is the only backend.** A PNG sequence is just another ffmpeg preset (`image2` muxer). No
  `IVideoBackend` abstraction; no native encoders, ever, in this plan.
- **Minimum ffmpeg 7.0.** Older is refused with the found version shown. A git/dev build
  (`ffmpeg version N-118xxx-g<hash>`, no semver) is accepted and labelled "dev build".
- **ffmpeg location**: a manual path the author set (persisted), then auto-search; the version is
  confirmed by actually running `ffmpeg -version`.
- **Persisted**: the manual ffmpeg path AND the last export parameters, in a new machine-local file
  `local.json` (Phase 2).
- **Folders**: temp files in `recordings/<level id>/.tmp/<job guid>/`; the result in
  `recordings/<level id>/` unless the author picks elsewhere. Deleting a level does **not** delete its
  recordings.
- **Profile transfer** gains a `Recordings` category, **off by default**.
- **Desktop only** (`FileSystemService.CanUseRawPaths`). The avatar is absent by default; the reflex
  bot is a toggle (default off). No player replay.

Facts from the code:

- `System.Diagnostics.Process` is unusable in an IL2CPP player here (`Assets/Code/Core/Utils/PathUtils.cs:278-293`).
  Nothing in runtime code launches a process yet. A P/Invoke launcher is needed, used **in the Editor
  too** (same path as the build).
- Fixed-step simulation is proven by `BotCorpusTests` (`Time.captureDeltaTime`);
  `PlayerService.ProcessTime` is the only simulation reader of `Time.deltaTime`. `AudioSource` does not
  follow `captureDeltaTime`, so audio is produced separately (Phase 6).
- The editor never applies the level camera to the real camera; `GameCameraService` is the reference
  (`CameraTransform.ApplyTo(camera, setAspect: true)`, `FrameBackground`).
- `OverlayUICompositeFeature` composites the UI onto every camera - the export camera must be excluded.
- Editor overlays are inframe objects answering `BaseInframeService.Hidden`, mostly via
  `EditorPreviewModeService.IsActive`; `InframeCameraRectService` stays visible in preview, so export
  needs its own hide.
- `covers-world` (`WorldCoverService`) disables only the main camera - a separate export camera keeps
  rendering while the modal is open.
- Gamma colour space, pass-through: readback bytes are the authored colours; RGB to YUV must be tagged
  BT.709.
- Level id: `_gameData.MetaInfo.Meta.LevelId` (`LevelId.value : Guid`), guard
  `_gameData.MetaInfo.IsValid()`; folder name `levelId.value.ToString()` (as `PathUtils.GetBackupsDirectoryInfo`).
- Per-level data lives in a sibling of `levels/`, never inside a level folder (`PathUtils.cs:42-44`).
- `ProfileManifest` is a generation-tracked domain (`[ModelGeneration(ModelDomains.ProfileManifest, ...)]`)
  storing `ProfileCategory` - **a new enum variant is a Rule 11 bump**.

## Architecture

```
VideoExportView (modal, covers-world)
   | status block <- FfmpegProbe        (locate, run -version, parse, list encoders)
   | parameters   <- LocalSettings      (last params + manual ffmpeg path)
VideoExportService - validates, resolves paths, owns the busy slot, runs one job
   |-- VideoExportSession  - captures/restores editor state, steps one output frame per engine frame
   |-- VideoFrameCapture   - export camera, render targets, AsyncGPUReadback, buffer pool
   |-- AudioCapture        - one WAV for the exported range
   |-- encoder thread      - drains the frame queue into ffmpeg's stdin
   `-- FfmpegEncoder       - pass 1 (video -> temp), pass 2 (mux with WAV -> output)
         `-- NativeProcess (P/Invoke: CreateProcessW / posix_spawnp)
```

- **Time**: output frame `k` (0-based) shows `t_k = T0 + k / outFps`; `T0 = FrameUtils.ToTime(startFrame,
  levelFps)`, `T1 = FrameUtils.ToTime(endBoundary, levelFps)`, `N = ceil((T1 - T0) * outFps - 1e-6)`.
- **Stepping**: `captureDeltaTime = 1/outFps`, `speedModifier = 1`, `playLevel = true`, loop off. At the
  end of every engine frame (`IPostLateTickable`) write `timeLevel = t_(k+1) - captureDeltaTime` so the
  next `PlayerService.Tick` lands on `t_(k+1)` exactly (no float drift).
- **Pre-roll** `min(PrerollSeconds, T0 - start of timeline)`, default 2 s, rendered but not captured.
- **Backpressure**: at most `MaxFramesInFlight = 8`; when full, block the main thread
  (`AsyncGPUReadback.WaitAllRequests()`, then the queue) - never pause the simulation (would break bot
  determinism).
- **Audio** is always a WAV first (48 kHz, stereo, float) in the job's temp folder; the mux pass adds
  it (`-c:v copy`). A PNG-sequence preset copies it beside the frames as `audio.wav`.

## Files

**Created** (all in `Services.GameEditor` unless stated; no new asmdef):

- `Assets/Code/Services/GameEditor/VideoExport/Models/` - `VideoExportSettings.cs`, `VideoExportRange.cs`,
  `VideoExportTimeline.cs`, `VideoExportProgress.cs`, `VideoPreset.cs`, `VideoQuality.cs`
- `.../VideoExport/Ffmpeg/` - `FfmpegRules.cs` (`MinVersion`), `FfmpegVersion.cs` (parser),
  `FfmpegLocator.cs`, `FfmpegProbe.cs` (status), `FfmpegEncoderList.cs`, `FfmpegArguments.cs`,
  `FfmpegEncoder.cs`
- `.../VideoExport/Native/` - `NativeProcess.cs`, `NativeProcess.Windows.cs`, `NativeProcess.Posix.cs`
- `.../VideoExport/Audio/` - `WavWriter.cs`, `AudioCapture.cs` (+ `OfflineAudioMixer.cs` under 6B)
- `.../VideoExport/` - `VideoFrameCapture.cs`, `VideoExportSession.cs`, `VideoExportService.cs`,
  `RecordingPaths.cs`, `CLAUDE.md`
- `Assets/Code/Services/GameEditor/ViewsUnmanaged/VideoExportView.cs`
- the local settings file's model + service (location: `Services.Shared/Storage/`, see below)
- tests in `Services.GameEditor.Tests`: `FfmpegVersionTests`, `FfmpegEncoderListTests`,
  `FfmpegArgumentsTests`, `VideoExportTimelineTests`, `WavWriterTests`, `RecordingPathsTests`
  (+ local settings round-trip test in `Services.Shared.Tests` if that assembly exists, else ask)
- `DocsPublic/<lang>/docs/<editor section>/video-export.md` for en, ru, zh

**Modified**:

- `Assets/Plugins/BH.SDK/Models/FileNames.cs` - `RecordingsDirectory = "recordings"`
- `Assets/Plugins/BH.SDK/Models/Profile/ProfileCategory.cs`, `Services/Profile/ProfileLayout.cs`
  (`PackOrder`, `RootOf`) - `Recordings`; plus the ProfileManifest generation bump (Phase 7)
- `Assets/Code/Core/Utils/PathUtils.cs` - `GetRecordingsDirectoryInfo([LevelId])`, mirroring backups
- `Assets/Code/Services/Root/ViewsUnmanaged/ProfileTransferWindowView.cs` (`Categories`,
  `OffByDefault`, `KeyOf`) + its UXML toggle `profile-transfer-recordings`
- `Assets/Code/Shared/Rendering/OverlayUICompositeFeature.cs` - camera exclusion
- `Assets/Code/Services/GameEditor/Services/EditorPreviewModeService.cs` - export hold;
  every `Hidden =>` override in `Services/GameEditor/Services/`, `InframeCameraRectService`,
  `ReflexDebugOverlayService`
- `EditorAvatarService.cs` - `ExportOverride`; `Services/Root/Services/PlayerService.cs` - `ApplySeed(int)`
- `EditorScope.cs` (registrations), `Views/EditorView.cs` (command + `AddChild`),
  `Models/Search/EditorCommandIds.cs` (`ExportVideo`), the Level-settings view hosting the button
- `Assets/UI Toolkit/UXML/Editor/EditorScreen.uxml` + the editor `.uss` per `.claude/rules/ui-toolkit.md`
- `DocsPublic/game/{en,ru,zh}.yaml`, `DocsPublic/values.yaml` (`ffmpeg.min_version`)
- `Assets/Code/Services/GameEditor/CLAUDE.md` (folder index row)

## Steps

Read first: root `CLAUDE.md`, `Assets/Code/Services/GameEditor/CLAUDE.md` and its `Services/`,
`ViewsUnmanaged/` CLAUDE.md, `.claude/rules/tests.md`, `.claude/rules/ui-toolkit.md`,
`.claude/rules/sdk-format.md`, `Assets/Addressables/CLAUDE.md`, `Docs/VERSION-BUMP.md`.

### Phase 0 - spike gate: NativeProcess (blocks everything else)

> **Progress (2026-10-02)**: step 1 landed - `VideoExport/Native/NativeProcess{,.Windows,.Posix}.cs`,
> `Tests/NativeProcessTests.cs`, and the temporary probe `VideoExport/Native/NativeProcessSpikeProbe.cs`
> (launch argument `-bh-spike-ffmpeg [path]`, logs `[spike]` lines to Player.log). The Windows half was
> run under .NET 8 outside Unity against ffmpeg 8.0: `-version`, a 120-frame stdin pipe into libx264,
> exit codes, Kill and a write into a dead child all behaved. In the Unity Editor the stdin test then
> FAILED (closing stdin did not end the child's input): under Mono, disposing a `FileStream` over the
> pipe's `SafeFileHandle` did not close the pipe. Reproduced with the Editor's own MonoBleedingEdge and
> fixed - stdin is now written through `WriteFile` and closed with `CloseHandle`, and the child
> inherits only its three handles (`PROC_THREAD_ATTRIBUTE_HANDLE_LIST`); the same checks then passed
> under both Mono and .NET 8.
>
> **Gate PASSED (2026-10-02)**, Windows IL2CPP player (`BH WIN_FREE_Release gv1.1.0`, Unity
> 6000.6.0f1), ffmpeg 8.0 gyan.dev: `-version` exited 0 with its version line; 120 frames of 64x64
> RGBA through the stdin pipe into `-f null -` exited 0 in 30 ms with empty stderr. The probe is
> deleted. The POSIX half is still unrun anywhere - V0 on macOS/Linux is its first real check.

1. **`NativeProcess`** (`IDisposable`):
   ```csharp
   public static NativeProcess Start(string exe, IReadOnlyList<string> args,
       bool pipeStdin, string stdoutFile, string stderrFile);
   public Stream StandardInput { get; }  // null unless pipeStdin
   public bool WaitForExit(int milliseconds);
   public int ExitCode { get; }
   public void Kill();
   ```
   - Windows (`#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN`): `CreatePipe` (inheritable read end,
     `SetHandleInformation` clears inherit on the write end), `CreateFileW` for both logs
     (inheritable), `CreateProcessW` with `STARTF_USESTDHANDLES | CREATE_NO_WINDOW`, command line quoted
     per `CommandLineToArgvW` rules; stdin via `new FileStream(new SafeFileHandle(write, true),
     FileAccess.Write)`; `WaitForSingleObject`, `GetExitCodeProcess`, `TerminateProcess`.
   - POSIX (`#if UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX || UNITY_EDITOR_OSX || UNITY_EDITOR_LINUX`):
     `pipe`, `open`, `posix_spawn_file_actions_adddup2` for 0/1/2, `posix_spawnp`, `write`, `waitpid`,
     `kill`; `signal(SIGPIPE, SIG_IGN)` once, `EPIPE` = "ffmpeg exited". Library `"libc"` (macOS) /
     `"libc.so.6"` (Linux).
   - Stdout goes to a file, not a pipe: no deadlock on a full stdout buffer, and the probe reads the
     file after exit.
2. **Gate, by the author**: a Windows IL2CPP player with a temporary debug command running
   `ffmpeg -version` through `NativeProcess`, logging exit code and the first stdout line. If it fails,
   **stop, record why in this plan, rename it `_FAILED`** - never fall back to `System.Diagnostics.Process`.
   Remove the debug command afterwards.

### Phase 1 - pure core + tests

> **Progress (2026-10-02)**: landed - `VideoExport/Models/*`, `Ffmpeg/{FfmpegRules,FfmpegVersion,
> FfmpegEncoderList,FfmpegArguments}.cs`, `Audio/WavWriter.cs`, `RecordingPaths.cs`, six test files.
> All 83 tests (these plus `NativeProcessTests`) pass under .NET 8 + NUnit against the real
> `BH.SDK.csproj`; not yet compiled by Unity. Corrections absorbed while writing:
> - NVENC `-cq 0` means "automatic", not lossless: Lossless there is `-tune lossless -preset p7`, and
>   the lossy steps carry `-rc vbr -cq N -b:v 0` (`-cq` alone is ignored under the default rate control).
> - SVT-AV1 has no lossless mode: its Lossless maps to High. libx265 Lossless is `-x265-params lossless=1`
>   (CRF 0 is not lossless there).
> - AMF/QSV/VideoToolbox/Media Foundation get `nv12`, not `yuv420p` (they reject planar input).
> - ProRes uses its profile on `prores_videotoolbox` too, not the hardware bitrate rule.
> - The file-name sanitizer the plan asked to reuse is `ShareSessionBase.FileNameOf`; it became
>   `protected internal` so `RecordingPaths` can call it.
> - `VideoPreset` gained `Encoder` and `SupportsQuality`; `VideoExportJob` lives beside it in `Models/`.

3. `VideoExportRange : byte { WholeLevel, LoopRange, Custom }`; `VideoQuality : byte { Draft, Standard,
   High, Lossless }`.
4. `VideoExportSettings` (struct): `Width 1920`, `Height 1080`, `Fps 60`, `Range`, `StartFrame`,
   `EndBoundary`, `Seed` (`LevelRules.NullSeed`), `Bot false`, `PostProcessing true`, `Effects true`,
   `Audio true`, `PrerollSeconds 2`, `PresetId "h264_mp4"`, `Quality High`, `FullChroma false`.
   `static Default`; `TryValidate(out string errorKey)`: even W/H in 16-7680, fps 1-240, preroll 0-10,
   `StartFrame < EndBoundary` when `Custom`.
5. `VideoExportTimeline` (readonly struct, doubles): `StartTime`, `EndTime`, `FrameCount`,
   `PrerollTime`, `PrerollFrames`, `TimeOf(k)` for `k` in `[-PrerollFrames, FrameCount]`.
6. `VideoExportProgress` (readonly struct): `Stage { Preparing, Preroll, Rendering, Encoding, Muxing,
   Done, Failed, Cancelled }`, `Frame`, `FrameCount`, `ElapsedSeconds`, `ErrorText`.
7. **`FfmpegVersion`** - `static bool TryParse(string firstLine, out FfmpegVersion v)`;
   `Major`, `Minor`, `Patch`, `bool IsDevBuild`, `string Raw`. Accepts `ffmpeg version 7.1.1-full_build-www.gyan.dev`,
   `ffmpeg version n7.1`, `ffmpeg version 8.0-essentials_build`, `ffmpeg version 7.0.2-static`,
   `ffmpeg version 6.1.1-3ubuntu5`, `ffmpeg version N-118215-g1234abcd-20250101` (dev). Anything else:
   `false`. `FfmpegRules.MinVersion = (7, 0)`; `bool IsSupported => IsDevBuild || (Major, Minor) >= MinVersion`.
8. **`FfmpegEncoderList.Parse(string) -> HashSet<string>`** (output of `-hide_banner -encoders`; skip
   the header up to the ` ------` line; name = token after the 6 flag chars).
9. **`FfmpegArguments`** - pure. `BuildVideoPass(job, encoder, tempVideoPath)`,
   `BuildMuxPass(tempVideo, wav, job)`. Input always
   `-hide_banner -loglevel error -y -f rawvideo -pix_fmt rgba -s {W}x{H} -framerate {fps} -i pipe:0`,
   then `-vf vflip,scale=out_color_matrix=bt709:out_range=tv,format={pixfmt}` +
   `-colorspace bt709 -color_primaries bt709 -color_trc bt709 -color_range tv` (ProRes/FFV1: full
   range `pc`). Presets (each offered only if one of its encoders exists):

   | Id | Container | Encoders, in order | Quality Draft/Standard/High/Lossless | pix_fmt (full chroma) |
   |---|---|---|---|---|
   | `h264_mp4` | mp4 | `h264_nvenc`, `h264_amf`, `h264_qsv`, `h264_videotoolbox`, `libx264`, `h264_mf`, `libopenh264` | libx264 `-crf 28/22/16/0 -preset veryfast/medium/slow/slow`; nvenc `-cq 32/26/19/0 -preset p4/p5/p7/p7`; others `-b:v 8M/16M/40M/100M` | yuv420p (yuv444p: libx264, nvenc) |
   | `hevc_mp4` | mp4 `-tag:v hvc1` | `hevc_nvenc`, `hevc_amf`, `hevc_qsv`, `hevc_videotoolbox`, `libx265` | libx265 `-crf 30/24/18/0`; hw as H.264 | yuv420p (yuv444p: libx265, nvenc) |
   | `prores_mov` | mov | `prores_ks`, `prores_videotoolbox` | `-profile:v 0/2/3/3` | yuv422p10le (yuv444p10le, `-profile:v 4`) |
   | `vp9_webm` | webm | `libvpx-vp9` | `-crf 40/32/24/0 -b:v 0 -row-mt 1` (`-lossless 1`) | yuv420p (yuv444p) |
   | `av1_mp4` | mp4 | `av1_nvenc`, `av1_amf`, `av1_qsv`, `libsvtav1`, `libaom-av1` | libsvtav1 `-crf 40/32/24/0 -preset 10/8/6/6`; hw `-cq` | yuv420p |
   | `ffv1_mkv` | mkv | `ffv1` | always lossless `-level 3` | yuv444p |
   | `png_sequence` | folder | `png` | n/a (quality hidden) | `rgba`, `-vf vflip` only, `-f image2 -start_number 1 <dir>/frame_%06d.png`, no mux pass |

   Mux audio: AAC `-b:a 320k` (mp4), `pcm_s16le` (mov), `libopus -b:a 256k` (webm), `flac` (mkv);
   always `-c:v copy -shortest`, `-movflags +faststart` for mp4/mov.
10. `WavWriter` - incremental RIFF/WAVE `IEEE_FLOAT` (tag 3), `Open/Write/Close` (patches sizes). Pure
    `System.IO`.
11. **`RecordingPaths`** - pure over a root dir: `LevelDir(root, levelId)`, `TempDir(root, levelId, job)`
    = `<level dir>/.tmp/<job guid>/`, `DefaultOutput(root, levelId, levelName, preset, utcNow)` =
    `<level dir>/<sanitized name>_<yyyyMMdd-HHmmss>.<ext>` (folder of that name for `png_sequence`;
    `_2`, `_3` suffix on collision). Name sanitized with the existing file-name sanitizer (grep `PathUtils`/
    `Core/Utils` for it; do not write a new one).
12. Tests (Rule 8 attributes; `Services.GameEditor.Tests` has `Metadata.cs`): every sample line of step
    7 incl. 6.1 refused and dev accepted; encoder list against a captured sample string; one
    `FfmpegArguments` case per preset (encoder, pix_fmt, colour tags, vflip, Lossless mapping); timeline
    (60/60 = FrameDuration, 60/30 halves rounded up, `PrerollTime == 0` at frame 1, `TimeOf(0) ==
    StartTime`, last `< EndTime`); WAV header round-trip; `RecordingPaths` (collision suffix, sequence
    folder, sanitized name).

### Phase 2 - storage: recordings folder and local settings file

> **Progress (2026-10-02)**: landed - `FileNames.RecordingsDirectory` (SDK), `PathUtils
> .GetRecordingsDirectoryInfo`, `Services.Shared/Storage/LocalSettingsService.cs` (registered in
> `RootScope`) + `LocalSettingsServiceTests`, `RecordingPaths.SweepTemp` + tests. 89/89 pass under
> .NET 8 outside Unity. Two shapes differ from the text below, both forced by the code:
> - `local.json` holds NAMED SECTIONS (`Get<T>(section, fallback)` / `Set<T>(section, value)`), not
>   one model: `VideoExportSettings` lives in `Services.GameEditor`, which `Services.Shared` cannot
>   reference. Each feature owns its section type (`ffmpeg`, `video-export`).
> - It writes through `FileLoaderService.WriteTextAtomic`, a new public face of the one atomic
>   write primitive, rather than a second temp-and-rename of its own.

13. `FileNames.RecordingsDirectory = "recordings"` (SDK - a constant, not a model change);
    `PathUtils.GetRecordingsDirectoryInfo([LevelId])` mirroring `GetBackupsDirectoryInfo`. Recordings
    sit beside `levels/` and `backups/`, never inside a level folder. Level deletion is NOT changed.
14. **Local settings file** - a machine-local JSON beside `settings.json`, for things that must never
    travel with a profile (the ffmpeg path is valid only on this machine). Client-side only, plain
    Newtonsoft, **not** an SDK model, no generation (Rule 11: a wholly new domain, not a bump). Not in
    any `ProfileCategory`, so profile transfer never carries it. Holds `FfmpegPath` (string, empty =
    auto) and `VideoExport` (`VideoExportSettings` minus `Range`/`StartFrame`/`EndBoundary`, which are
    per-level). Load once, defaults on missing/corrupt (log via `BHLogger`), save atomically
    (write `.tmp`, `File.Replace`/move). File `local.json` at the persistent-data root, read and written
    by `LocalSettingsService` in `Services.Shared/Storage/`, registered in `RootScope`. Its header
    comment states the rule for what belongs there: machine-specific, never travels with a profile,
    never an SDK model.
15. Temp hygiene: at the start of each export, delete every `recordings/<level id>/.tmp/*` that is
    not the current job (leftovers of a crash); after any job end, delete its own temp dir and
    `.tmp` itself if empty.

### Phase 3 - ffmpeg detection and status

> **Progress (2026-10-02)**: landed - `FfmpegLocator`, `FfmpegProcess`, `FfmpegProbeResult`,
> `FfmpegProbeRunner` (pure, never throws), `FfmpegProbe` (the editor service, result cached in a
> static per app session). Amendment decided with the author: a LISTED hardware encoder is not a
> working one, so each is test-encoded (`FfmpegArguments.BuildEncoderTest`, 0.1 s of black into
> `-f null -`) before a preset may pick it; every process is killed and disposed on every path,
> because IL2CPP turns a stray exception into a crash. Checked against the real ffmpeg 8.0 here:
> Ok, h264/hevc/av1 resolve to NVENC.

16. **`FfmpegLocator.Candidates()`** in order: `LocalSettings.FfmpegPath` (if set); `BH_FFMPEG`;
    `<persistentDataPath>/tools/ffmpeg[.exe]`; every `PATH` entry; fixed places - Windows
    `%LOCALAPPDATA%\Microsoft\WinGet\Links\ffmpeg.exe`, `C:\ffmpeg\bin\ffmpeg.exe`,
    `%ProgramFiles%\ffmpeg\bin\ffmpeg.exe`; macOS `/opt/homebrew/bin/ffmpeg`, `/usr/local/bin/ffmpeg`;
    Linux `/usr/bin/ffmpeg`, `/usr/local/bin/ffmpeg`, `/snap/bin/ffmpeg`. First existing file wins.
17. **`FfmpegProbe`** (service, cached per app session, `Refresh()`):
    `Status : byte { Unsupported (platform), NotFound, Failed (would not run / non-zero exit),
    TooOld, Ok }`, plus `Path`, `FfmpegVersion Version`, `IReadOnlyList<VideoPreset> Presets`,
    `IReadOnlyList<string> Searched`, `string ErrorText`. Runs `-version` (stdout to a temp file, 5 s
    timeout, then `Kill`), parses line 1, then `-hide_banner -encoders` -> presets. `Ok` requires
    `IsSupported` and at least one preset. Runs off the main thread (`UniTask.RunOnThreadPool`); the
    view shows "Checking...". A manual path that fails is reported as such - no silent fallback to
    auto-search (the author asked for that file).

    > **Amended 2026-10-02 (author's decision).** `-encoders` lists what the build CONTAINS, not what
    > the machine can run - the author's own build lists `h264_nvenc`, `h264_amf` and `h264_qsv` at
    > once, so "first listed" picks NVENC on a machine without NVIDIA and the export fails. The probe
    > therefore TEST-ENCODES every hardware candidate (`_nvenc`/`_amf`/`_qsv`/`_videotoolbox`/`_mf`)
    > before `Resolve` sees it: `-f lavfi -i color=black:s=256x256:d=0.1 -c:v <encoder> -f null -`,
    > `ProbeTimeoutMs`, exit 0 = works. Software encoders are trusted from the listing. A preset's
    > candidates are tried in order and the first working one wins; the result is cached with the rest
    > of the probe.
    >
    > **Error handling is a requirement, not polish** (the author: IL2CPP fails on anything). Every
    > native call and every process interaction is wrapped at the service boundary: an exception
    > becomes `Status = Failed` / a `Failed` progress with its message, is logged through `BHLogger`,
    > and never escapes into Unity's player loop, a UniTask continuation or the encoder thread
    > unobserved. A process that is started is always killed and disposed on every exit path.

### Phase 4 - render path

> **Progress (2026-10-02)**: landed as written, with one move: the URP half of the export camera
> (`CopyUrpSettings`, `MsaaSamples`) is `GamePlayer/Utils/ExportCameraUtils.cs`, since
> `Services.GameEditor` has no URP reference. `PostLateTick` runs in PreLateUpdate after
> `ScriptRunBehaviourLateUpdate`, i.e. before rendering - recorded in `VideoExportSession`'s header.

18. `OverlayUICompositeFeature`: `public static Camera ExcludedCamera;` - early return for it in the
    per-camera pass; reset with the file's other statics.
19. `EditorPreviewModeService`: `IsExporting`, `SetExporting(bool)` (fires `Changed`),
    `OverlaysHidden => IsActive || IsExporting`; `Dispose` clears it. Every `Hidden =>` answering
    `_preview.IsActive` switches to `OverlaysHidden`; `InframeCameraRectService` and
    `ReflexDebugOverlayService` add `IsExporting`. `EditorCameraService` untouched.
20. `EditorAvatarService.ExportOverride : BotKind?` - while set, `ActiveBot` returns it and the avatar
    exists iff not `BotKind.None` (same create/destroy path as the `editor-player-active` toggle);
    clearing restores the author's toggle.
21. `PlayerService.ApplySeed(int)` - re-resolves the seed with this as top override (the block
    `ResumeExistingLevel` runs); exposed through `CurrentSeed`.
22. **`VideoFrameCapture`** - as in the old plan step 14: own camera "BH Video Export Camera" copying
    the main camera's projection/culling/volume/AA, `renderPostProcessing` per settings,
    `R8G8B8A8_UNorm` target with MSAA + resolved target; `Apply(LevelFrameState)` sets camera transform,
    aspect, `CameraMath.CalculateTargetRect` letterbox rect, background, clears the whole target black;
    `Capture(k)` arms a blit + `AsyncGPUReadback` in `endCameraRendering`; pooled `byte[]`
    (`MaxFramesInFlight + 2`), reorder buffer so frames reach the encoder in index order; `InFlight`.
23. **`VideoExportSession`** (`IPostLateTickable`) - captures and restores in reverse on every path:
    `captureDeltaTime`, `targetFrameRate`, `vSyncCount`, `runInBackground`, `Random.state`,
    `PlayData.timeLevel/playLevel/speedModifier/loopRangeActive`, `LevelPlayer.AudioMuted/GameVolume/
    PostProcessingActive/EffectsActive`, `CurrentSeed`, `ExportOverride`, `IsExporting`. Seeks to the
    pre-roll start, 3 uncaptured warm-up frames, then per `PostLateTick`: capture `k`, `Apply`, advance,
    backpressure, rewrite `timeLevel`. Confirm in VContainer's `PlayerLoopHelper` that `PostLateTick`
    runs after `LateUpdate` and before rendering; write the finding in the class header. **If V2 shows
    an offset, stop and report - no offset by trial.**

### Phase 5 - encoder, service, window

> **Progress (2026-10-02)**: landed - `FfmpegEncoder`, `VideoExportService`, `VideoExportView`, the
> `video-export-view` block in `EditorScreen.uxml` + its `EditorStyle.uss` classes, the command
> `cmd_editor_export-video`, and an `export-video` button under Open Level Folder in Level Settings'
> side column. Every text in the window is set from code (`runtime-text`), since a markup binding
> needs the id the table assigns on import. The DSP warning is computed from the level before the
> run, not reported after it. 76 keys per language imported (`added: 228`).

24. **`FfmpegEncoder`** - `Begin(job)` spawns pass 1 with `pipeStdin` (stderr to
    `<temp>/ffmpeg-pass1.log`); `WriteFrame(byte[])` on the encoder thread; `Finish(wav, progress)`
    closes stdin, polls `WaitForExit(500)` reporting `Encoding`, runs pass 2 (`Muxing`) into the output
    path when there is a WAV, else moves the temp file into place; non-zero exit -> last 20 stderr lines
    as the error. `Abort()` kills, deletes temp and any partial output it created.
25. **`VideoExportService`** (`EditorScope`): `Progress`, `IsRunning`,
    `UniTask<bool> RunAsync(settings, outputPathOrNull, CancellationToken)`:
    `_busy.TryEnter` or false; probe must be `Ok`; validate; resolve range (`LoopRange` read before the
    session disables the loop); output = given path or `RecordingPaths.DefaultOutput`; temp dir; save
    the parameters to local settings; encoder thread (`IsBackground`); `Begin`, `AudioCapture`, session;
    on done `Finish` then cleanup; on cancel/failure `Abort`, cleanup, `UserLogger.ErrorKey` with the
    text. `Dispose` cancels.
26. **`VideoExportView`** - the `GeneratorsView` shape exactly (plain `View`, `DetachWhenHidden`,
    `SubscribeCancelWindow` in Show/Hide, `SubscribeBackdropClose`, `Open()` guarded by
    `MetaInfo.IsValid()`), registered `"video-export-view"`, `AddChild` in `EditorView`. UXML next to
    `generators-view`, `safe-area-bleed covers-world`. Sections:
    - **ffmpeg status**: state line (Checking / Not found / Could not run / Too old: found X, need 7.0+ /
      OK: version, "dev build" tag), path, buttons **Choose ffmpeg...** (file picker; saves
      `FfmpegPath`, re-probes), **Use auto-search** (clears it; visible only when set), **Check again**,
      **How to install** (docs link). On `NotFound` a collapsible list of searched paths.
    - **Parameters** (disabled unless `Ok`): preset (only resolved ones), resolution presets
      1280x720/1920x1080/2560x1440/3840x2160 + custom, fps 24/30/50/60/120 + custom, range, quality
      (hidden for `png_sequence`), full chroma (only when supported), seed, bot, post-processing,
      effects, audio, pre-roll.
    - **Output**: read-only path showing the default (`recordings/<id>/<name>_<ts>.<ext>`), **Choose...**
      (`SaveFileAsync`, or `PickFolderAsync` for a sequence), **Reset to default**. The chosen path is
      per-open only, not persisted.
    - **Export** (`BusyButtonView` with `available: () => probe.Ok && valid`) / **Close**. While
      running: progress bar, frame k/N, elapsed, estimate, live preview (resolved texture, every 10th
      frame), **Cancel**. After success: **Show in folder** (`FileSystemService.OpenFolder`) and
      **Open recordings folder**.
27. Command `EditorCommandIds.ExportVideo = "cmd_editor_export-video"`, category `Level`, no shortcut,
    `canExecute: _gameData.ValidLevel && _fileSystem.CanUseRawPaths && !_export.IsRunning`; a button in
    the Level settings area opening the view (find where level-wide actions now live - the package
    export moved to `ShareView`; put it beside the most fitting one and say where).
28. Strings into `DocsPublic/game/{en,ru,zh}.yaml`, then the `localization-sync` skill (Import). No keys
    built from runtime prefixes (`LocalizationCoverageTests`).

> **Revision after the first hand test (2026-10-03)**, decided with the author: the bot is a choice
> (`VideoExportSettings.BotKind`: none / Reflex - the default / Warm), hits do nothing during an export,
> the warm bot bakes inside the run as a `Baking` stage with its own progress, and the simulation
> substeps to `MinSimulationRate` (60 Hz) below it. The window: one row and one `?` per option, a
> coloured ffmpeg card (`--color-success` joined the warning/error pair in `Style.uss`), the parameters
> hidden and the preview filling the window while a run is going, and a note in place of the preview
> whenever no frame exists (a released render texture drew white). "Show UI" was asked for and
> dropped: the export camera composites no UI at all.

> **Revision 2 (2026-10-03)**: the format is two choices, container and codec, over one flat table
> (`FfmpegArguments.Definitions`, first-build ids kept), plus GIF / animated WebP / APNG, JPEG / WebP /
> TIFF sequences and sound-only WAV / FLAC / MP3 / Opus. The window shows the sound codec and the
> resulting file read-only, warns not to close or minimize the game during a run, and a stopped run
> clears its progress. AV1 on NVENC moved to constant QP after `-cq` was measured producing an
> undecodable stream. The seven old `editor_video-export_preset_*` keys were removed from the YAML and,
> with the author's permission, from the table (`Remove Keys Missing From YAML`).

> **Revision 3 (2026-10-03)**: branch 6A after all, as the DEFAULT, with 6B kept as the fallback:
> the author called track effects critical, and they run in Unity's AudioMixer. `EngineAudioCapture`
> records the engine's mix through AudioRenderer; the spike's four checks (works in IL2CPP, no
> per-frame reseek by TrackTimeControl, within one frame over 3+ minutes, nothing audible) are the
> author's build to answer. Also fixed: `LocalSettingsService.Get` gave a key the stored section
> lacked the TYPE's default instead of the fallback's - so the BotKind default could not have applied
> to a local.json from the first build, as Revision 1 claimed it would.

> **Revision 4 (2026-10-03), final**: AudioRenderer delivered no samples at all in an IL2CPP player
> (`empty 11237` of `pumped 11237`) and is gone. The sound with effects is recorded in REAL TIME
> instead, by tapping the AudioListener (`EngineAudioPass` + `ListenerTap`), on a second timeline in
> `GamePlayer`: `LevelPlayer.StartAudioClock` makes the audio half of every frame follow real time off
> `dspTime` while the visuals follow the stepped time, so sound records in parallel with the frames
> and a run lasts max(render, range). `SoundAfterFrames` (off by default) records it after the last
> frame instead, for a level heavy enough to make the parallel sound stutter. The window shows frames
> and sound as two timelines, freezes the last frame after a run, and colours the result line. The
> running warning says only "do not close" - a phone has no minimize. Verified by the author in a
> Windows IL2CPP build: effects audible, sound in sync, `start 0 frames`.

### Phase 6 - audio (spike, then one branch)

> **Progress (2026-10-02)**: **branch 6B**, without the 6A spike - the author asked for every phase
> in one pass, which an IL2CPP spike cannot fit. `Audio/OfflineAudioMixer` + `AudioCapture` +
> `OfflineAudioMixerTests` (7). The pan law is an approximation, flagged in the mixer's header.

29. Spike `AudioRenderer` (author checks all four: works in a Windows IL2CPP player; `TrackTimeControl`
    does not reseek every frame; WAV vs song off by < 1 output frame at start and end of a 3+ min level;
    editor UI sounds absent or silenced).
30. **6A** (passes): `AudioCapture` renders `GetSampleCountForCaptureFrame()` samples per `PostLateTick`
    from `k = 0` into the `WavWriter`; session sets `AudioMuted = false`, `GameVolume = 1`,
    `AudioListener.volume = 1` (captured/restored).
31. **6B** (fails): `OfflineAudioMixer` reproducing `BuildAudioJob` per sample (track span, offset,
    speed incl. negative, linear interpolation over `AudioClip.GetData`, resampled to 48 kHz, `Volumes`
    keyframes via `FrameMath`, `Volume`, Unity's `panStereo` law cited); DSP effects not reproduced -
    the window warns when an exported track has active effects. Tests over synthetic PCM.
32. Record the branch and why in `VideoExport/CLAUDE.md`.

### Phase 7 - profile transfer: `Recordings` category (a ProfileManifest bump)

> **Correction (2026-10-02): NO bump.** `ProfileManifest` is not in the `gv1.1.0` release (SDK
> commit 9311b96 has no such file; it arrived in 48cedbf on 2026-10-02), so no player has one on
> disk and `ProfileCategory.Recordings` was added in place. Landed: the category (off by default),
> `ProfileLayout`, both profile views, the UXML toggle, a `Layout_MapsEveryPathToItsCategory` line.
> `.tmp/` is excluded by ONE SDK rule, `ProfileLayout.IsTransient` (name: `FileNames.RecordingsTempDirectory`,
> which `RecordingPaths` reads): `CategoryOf` answers `None` for it, so the reader drops one an archive
> carries, the writer skips it, and the export size estimate does not count it.

33. Run the `version-bump` skill for an **mg** bump of the `ProfileManifest` domain
    (`ModelGenerations.Current + 1`, snapshot of the old manifest shape, migrator - trivially identity
    since old flags stay valid). Follow `Docs/VERSION-BUMP.md` "After release: the full procedure"
    exactly; the `roslyn-rebuild` skill if generator output is involved.
34. `ProfileCategory.Recordings = 1 << 6`, added to `All`; `ProfileLayout.PackOrder` (last - largest),
    `RootOf` -> `FileNames.RecordingsDirectory`. `ProfileTransferWindowView`: add to `Categories` and
    `OffByDefault`, a `KeyOf` string, the UXML toggle `profile-transfer-recordings`. Check every
    `ProfileCategory.All` use in `ProfileTransferService` (pre-import backup, `ExportableCategories`,
    merge rules) and decide per use whether multi-GB video belongs there; Merge for recordings = add,
    keep local on same path (like Backups/Reports). Exclude `.tmp/` from packing.
35. `ProfileArchiveTests` (SDK) gain a recordings round-trip; run the SDK tests headless
    (`dotnet test` on `BH.SDK.csproj`) as well as in Unity.

### Phase 8 - documentation

> **Progress (2026-10-02)**: landed - `VideoExport/CLAUDE.md` (+ index row), DocsPublic
> `2_editor/7_reference/18_video-export.md` in en/ru/zh, `ffmpeg.min-version` and four
> `video-export.*` numbers in `values.yaml`, a Recordings row on `14_profile-transfer` in every
> language. The site build was not run.

36. `VideoExport/CLAUDE.md` via `new-claude-md`: stepping contract, restore list, separate camera,
    why `NativeProcess`, the audio branch, the version gate. Row in `Services/GameEditor/CLAUDE.md`.
37. DocsPublic page (en, ru, zh; read `DocsPublic/CLAUDE.md`): what export produces, every option,
    installing ffmpeg per OS (winget / Homebrew / distro - note Ubuntu 24.04's apt ships 6.1, below the
    minimum), the manual path, `BH_FFMPEG`, `tools/`, the `recordings/` folder, limitations.
    `ffmpeg.min_version` in `DocsPublic/values.yaml` (one number, one owner: `FfmpegRules.MinVersion`).
    Profile-transfer page gains the Recordings category.

## Verification

Tests per `Docs/TESTING.md`: Pinpoint for the new tests, then Pinpoint assemblies
(`Services.GameEditor.Tests`, `Shared.Tests`, `Services.Root` tests if profile transfer has them, SDK
headless). Report real numbers.

By hand, Editor first, then a Windows IL2CPP player:

- **V0 status**: no ffmpeg -> "Not found" + searched list, Export disabled. An ffmpeg 6.x binary set as
  manual path -> "Too old: 6.x". A gyan.dev 7.x/8.x build -> OK with version; a git build -> OK "dev
  build". A non-ffmpeg exe as manual path -> "Could not run". Restart the game: manual path persists.
- **V1 nothing leaks**: grid, gizmos, selection, preview avatar on; export 5 s PNG sequence - none of
  them in any frame; with Bot on the avatar is present and moves.
- **V2 frame-exact**: 120-frame level at 60 fps, a text object showing its frame number; 60 fps export:
  PNG `n` shows `n`; 30 fps: PNG `n` shows `2n - 1`.
- **V3 orientation/colour**: `#FF0000` square top-left on `#00FF00`: PNG exact; H.264 in Chrome top-left,
  within +-2 per channel.
- **V4 letterbox**: 4:3 level camera at 1920x1080 - black side bars, undistorted.
- **V5 restore**: after success and after cancel - playback speed, loop range, mute, post-processing,
  preview avatar, seed, frame cap all as before.
- **V6 folders**: default output lands in `recordings/<level id>/`; a chosen path is honoured and nothing
  but `.tmp` cleanup touches `recordings/`; after a killed-ffmpeg failure no partial file and no `.tmp`
  left; deleting the level leaves `recordings/<id>/`.
- **V7 long level**: 3+ min at 60 fps H.264 High - audio in sync at the end; cancel stays responsive.
- **V8 profile**: export a profile - Recordings unticked by default; ticked -> videos in the archive
  and back after import on a clean profile; an older build refuses the new archive
  (`NewerGenerationException`), an archive from the previous build imports.
- **V9 editors**: ProRes and the PNG sequence + `audio.wav` import into DaVinci/Premiere at the right rate.

## Out of scope

Mobile export, any non-ffmpeg backend, bundled encoders, downloading ffmpeg for the author, transparent
background, player-run replay, headless `--render`, real-time capture, any change to the level format
or `UserSettings`.
