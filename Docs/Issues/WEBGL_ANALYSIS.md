# WebGL feasibility

> **Status:** analysis only, 2026-09-21. No code was written, nothing was measured, no build was
> attempted. Every number below is a reading of the repository as it stands, not a result. The three
> experiments in the last section are what would turn this into a `_HISTORY`.

Answers one question: **can Bullet Hero ship in a browser, and what has to be cut for it.**

The short answer is that a **level player** can, on WebGPU, and the **editor** cannot, at any level
of cutting. The blockers are architectural - the DOTS render path, the "a level is a folder of
files" model, and `AudioClip.GetData` - not a list of small incompatibilities.

This is consistent with what `GamePlatform` already says: *"consoles and servers are out of reach,
so a value for them would be a promise the project cannot keep. WebGL is absent for the same
reason."* This document is the reasoning behind that sentence, written down so the idea does not
cost a session every time it comes up.

## The root question, which decides everything else

**Level content draws through Entities Graphics** (`com.unity.entities.graphics 6.6.0`), i.e.
`BatchRendererGroup`. BRG needs compute shaders and structured buffers. **WebGL2 / GLES3 has
neither**, so on the classic WebGL backend there is no render path for level content at all - not a
slow one, none.

Two ways past it, and the choice is the whole project:

- **Unity 6's WebGPU backend.** Compute exists there, so BRG has what it needs. Browser reach is
  the cost: Chromium is fine, Safari arrived late, Firefox is the open question. **Unverified -
  nobody here has built it.** This is experiment 1 below and it is worth doing before anything else
  in this document is read twice.
- **A second render path outside DOTS**, `RenderMeshIndirect`/`RenderMeshInstanced` fed from the
  same job output. That is a parallel implementation of `RenderInstancesSystem` maintained forever
  against the DOTS one, for one platform. Priced here so it is not proposed as a small thing.

**If experiment 1 fails, the hypothesis is closed and the rest of this file is moot.**

## What else breaks, assuming the render path is solved

### Threads do not exist

`ProjectSettings` has `webGLThreadsSupport: 0`. wasm threads need `SharedArrayBuffer`, which needs
COOP/COEP headers from whoever hosts the build - a constraint on the distribution channel, not on
the code. Without them:

- The **21** `ScheduleParallel` / `IJobParallelFor` / `IJobFor` sites collapse onto the main thread.
  Burst still applies (it AOT-compiles to wasm), so this is a throughput loss, not a correctness
  one - but the per-frame peak on a heavy level is the thing that was parallel for a reason.
- Every `UniTask.RunOnThreadPool` runs **synchronously on the main thread**: `FileLoaderService`,
  `LevelArchiveService`, `RawEditService`, `StatisticsStore`, `SerializationReport`,
  `EditorService`. Each one becomes a frame hitch proportional to the level's size. The comment in
  `LevelArchiveService` about returning to the main thread on the way out stops meaning anything,
  because it never left.

### Audio is the worst of it, and this is a rhythm game

- **`AudioClip.GetData` is not supported on WebGL in any load mode.** `AudioLoadMode.DecompressOnLoad`
  exists precisely so that samples stay resident and the waveform can be built; on WebGL that
  guarantee is unavailable, so `AudioWaveformCache` returns null always and the beat timeline draws
  nothing. This is not a setting that can be forced - it is the platform.
- `UnityWebRequestMultimedia.GetAudioClip` yields a streaming clip; formats are whatever the browser
  decodes (MP3 safe, OGG not uniformly). `ResourceUtils.GetAudioTypeFromFileExtension`'s set
  narrows.
- Timing runs through WebAudio. `dspTime` fidelity and seek accuracy there are the open risk, and
  for this genre a drift of tens of milliseconds is the product failing, not degrading. Experiment 2.

### A level is a folder of files, and a browser has no folders

**138** files under `Assets/Code` and the SDK touch `System.IO`. `persistentDataPath` maps to IDBFS:
in-memory with an asynchronous flush, no real disk, no durability story that `WriteDurability`
recognises. More importantly the **portability claim** - zip the folder, send it, unzip, play -
has no browser equivalent: import is an `<input type=file>`, export is a blob download, both through
a JS bridge that does not exist. That means a new `Specifics.Web` assembly implementing
`INativeStorage` / `ISafNative`-shaped seams.

`ARCHIVE_HISTORY.md` already records the same conclusion from the other end: *"iOS and WebGL have no
import or export, since neither has a native picker."*

### Memory and payload

`webGLMaximumMemorySize: 2048`, `webGLMemorySize: 32`, geometric growth. An author is allowed to
refuse texture compression outright (`TextureCompressionKind.Refuse`), which `TEXTURE_LOADING.md`
already prices as quadrupling a phone's texture memory - in a browser tab that is an OOM, not a
slowdown. A web build needs its own `TexturesGraphicsSettings` resolution: compression forced, size
capped low, and the author's refusal deliberately overruled. That is a policy decision, and it is
the first place where the web build stops rendering what the author authored.

### The cheap part

`Specifics.Steam` (3 files, native `Facepunch.Steamworks.*.dll`) and `Specifics.Android` (5 files,
JNI/SAF) simply do not compile in. The layer is already built for this - it answers downwards
through delegate seams - so excluding them is asmdef work, not surgery. What it needs alongside is a
`GamePlatform` member, a `BH_BUILD_WEB` symbol, the paired combined symbols, and a `BuildSpec` asset,
per `BUILD_SPECIFICATIONS.md`.

### What does NOT break

- **BouncyCastle 2.7.0 and SharpZipLib 1.4.2 are fully managed** - tar.gz and OpenPGP compile. They
  are just slow on the main thread (see Threads).
- **UI Toolkit into its own render texture** plus `OverlayUICompositeFeature` and URP
  post-processing are ordinary URP work. HDR shipping off everywhere helps here.
- **Addressables and Unity Localization** work over HTTP; that is their native shape.
- **`BH.SDK.Roslyn.dll`** is editor-only and never enters a player build.
- **VFX Graph** is GPU-simulated, so it needs compute like BRG does - but it is already declared
  optional and is 6 `.vfx` assets. On WebGPU it returns; on WebGL2 it is switched off and nothing
  structural follows.
- **IL2CPP** is the only backend, which is what WebGL wants anyway. Newtonsoft plus the generators'
  reflection will need `link.xml` entries once stripping bites - `IL2CPP_CHECKS.md` is the file that
  already tracks that class of problem.

## What a shippable web build actually contains

| Cut | Size of the cut |
|---|---|
| The level editor, whole | 474 files under `Services/GameEditor` |
| Archive import/export, encryption, passphrases | `LevelArchiveService`, everything in `ARCHIVE_HISTORY.md` |
| The waveform and the beat timeline | follows from `GetData` |
| Steam, Android SAF, every native picker | `Specifics.*` |
| VFX Graph effects | 6 `.vfx` (WebGL2 only; WebGPU keeps them) |
| MSAA, full render scale | web profile forces FXAA and a cap |
| The player's own levels from disk | builtin `StreamingAssets/levels/` plus levels fetched by URL |
| Durable statistics and backups | IndexedDB, best-effort, `StatisticsStore` / `LevelBackupService` |

What is left is the player, the menu, settings, and controls (keyboard + mouse + touch) - a
**showcase**, a way to try a level from a link before installing. That is a real product goal for a
game that wants a community and a website, and it is not the same product as the desktop build.

## Why the editor cannot be cut down instead

Three of its foundations are individually unavailable, and each one is load-bearing:

- **No waveform** - the beat grid the whole timeline hangs off is authored against it.
- **No file system** - the operation graph, autosave, backups and the dirty-state machinery all
  assume a level folder that outlives the tab.
- **No thread pool** - every save, archive and re-serialize freezes the frame it happens on, in a
  surface where those happen constantly.

Shipping a degraded editor would mean authoring levels that behave differently from the ones the
desktop editor produces, in a format whose whole point is that it is one format. Not worth it.

## The three experiments that would settle this

In order. Each one can kill the hypothesis, and 1 and 2 are hours of work, not days.

1. **An empty scene with Entities Graphics drawing one batch, built for WebGPU.** Does BRG draw at
   all, in which browsers, at what frame cost. If it does not draw, stop.
2. **`GetAudioClip` over HTTP, then measure drift** of the playback clock against real time over
   three minutes, plus seek accuracy. A drift above ~20 ms means a separate timing layer, which is
   its own project and should be priced before anything is promised.
3. **A frame profile of a heavy corpus level with no threads**, to find out what the 21 parallel job
   sites actually cost when serialized.

Until at least 1 and 2 have numbers, nothing here should be quoted as a decision - this is a reading
of the repository, and the only honest verdict it supports is *"plausible as a player on WebGPU,
refused as an editor on structural grounds."*
