# UI fill cost on a phone

> **Status:** fixed pending a device check, 2026-09-24. The stencil clip on the Settings panel is
> gone, and a view that covers the screen now turns the world camera off (`WorldCoverService`).

Once the level itself ran at a flat 60 on Android (`CAMERA_LETTERBOX_HISTORY.md`, the FXAA default),
the frame drops that were left were in the UI: Settings, and to a lesser degree the pause and level
screens. This file is what the device said about them.

All numbers: Xiaomi 2209116AG, Android, Vulkan, release build (gv0.16.1), 2400x1080, FXAA, target
60. Per-view lines from `--frame-stats` (`Docs/LAUNCH-ARGUMENTS.md`), which segments by the view on
top of the ViewManager stack and carries `FrameTimingManager`'s GPU and CPU time; Snapdragon Profiler
realtime metrics over the same seconds.

## What it is

**The phone is GPU-bound in the UI, on FILL.** CPU main thread sits at 8-12 ms on every screen; GPU
time is what moves with the screen, and what moves in the GPU counters is untextured fragments.

| view | GPU p50 / p95 ms | fps | fragments per frame |
|---|---|---|---|
| StartMenuView | 10.4-11.7 / 11.6-12.9 | 59-60 | ~10.9 M |
| LevelsView | 11.8 / 13.7 | 59 | ~11.6 M |
| LevelView | 15.8 / 16.5 | 59 | ~16 M |
| GamePauseView | 16.5 / 16.9 | 59 | ~20 M |
| SettingsView, as shipped | 15.5-19.8 / up to 21.9 | 47-57 | ~20 M |
| SettingsView, no stencil clip | 14.5-16.5 / 17.6-18.6 | 56-58 | ~15.6 M |

(fragments per frame = Snapdragon `Fragments Shaded / Second` / the fps. Captures
`SDP_2026-09-24_16-38-47` for the shipped rows, `17-37-28` and `17-42-44` for the last.)

A full screen is ~2.6 M fragments, so Settings as shipped was ~3.5 screens of fill above the menu,
and `Textures / Fragment` fell from 2.47 to 1.39 when it opened: the extra work is solid fill, not
text and not images.

## The stencil clip on a screen-sized panel - fixed

`.bg1` rounds its corners and clips (`overflow: hidden`), and a ROUNDED clip is the one UI Toolkit
cannot express as a clip rect in the shader: it writes the shape into the stencil on the way in and
again on the way out. The Settings root is a `.bg1` the size of the screen, so that is two more
screen-sized fills a frame.

Measured with a `--ui-clip` launch switch on one build (removed once settled): the shipped rounded
clip against `rect` (clip kept, corners squared - a clip rect) and `none` (corners kept, no clip).
`rect` and `none` came out the same, ~4.5 M fragments a frame (~1.7 screens) and 1.5-3 ms of GPU
below the rounded clip - so the cost is the stencil, not the rounding.

**Fix:** `.bg1--screen` in `Style.uss` - a screen-sized `.bg1` is SQUARE, which also makes its clip a
clip rect. First shipped as `overflow: visible` plus a bottom padding on Settings alone; the rounded
corners of a panel that fills the screen looked wrong, so every screen-sized `.bg1` went square
instead - the three settings screens, the error screen, the editor's generator and beat windows.
Small `.bg1` windows (pause, quit, dialogs) keep radius and clip: its cost scales with area.

## The world drawn behind an opaque screen - fixed

After the stencil fix Settings was still ~4 ms of GPU and ~4.7 M fragments (~1.8 screens) above the
menu, and dropped to 16/33 ms frames on its two longest tabs. A single-frame Vulkan snapshot of the
Graphics tab (`SDP_2026-09-24_17-53-46`, `gfxrecon-convert` over the zlib-unwrapped `.gfxrz`) showed
what the submitted frame contained:

| pass | target | work |
|---|---|---|
| UI panel | own RGBA + D24S8, 2400x1080 | 74 draws, ~65k triangles, 61 stencil-reference changes |
| colour-grading LUT | 1024x32 | 1 draw |
| the menu scene | 2400x1080 | 79 draws |
| post-processing + FXAA | 2400x1080 | 1 full-screen draw, the heaviest shader in the frame |
| final blit + UI composite | swapchain | 2 full-screen draws |

The Settings panel is opaque (`--color-background1`, rgb 26/26/26) and covers everything but the
safe-area margins, so the scene, its post-processing and the final blit are all drawn and never
seen. **Fix:** `covers-world` on the view's root and `WorldCoverService`, which disables the world
camera while such a view is shown and presents the UI through a clearing presenter instead (in the
game, through `GameCameraService`'s own). Rendering only - the level keeps simulating, which the
editor needs, since it plays on under its settings screens.

## Still open

- **Not yet measured on the device**: Settings with the world camera off. Expected near the menu's
  ~11 ms of GPU, from the pass list above; a `--frame-stats` run on the Graphics and Game Editor tabs
  settles it.
- **~30 small stencil masks remain inside Settings** (61 stencil-reference changes in one frame):
  `.slider-progressbar1 .unity-base-slider__tracker`, `.btngroup1 .unity-button-group`, popup
  fields and the like - rounded and clipping. Small in area, so cheap in fill; what they cost is
  batching (74 draws). Not worth touching until a measurement says otherwise.
- **`covers-world` on the editor's generator and beat windows** (unmanaged views, which is why
  covers are found in the tree rather than in the ViewManager stack) - nothing in either needs the
  world drawn behind it, but that is the author's reading, not a measurement.
- **The pause screen costs ~5 ms of GPU** over gameplay (16.5 against 11.5) with a small `.bg1`
  window and a full-screen dimmer. Not investigated.

## Hypotheses ruled out by measurement - do not re-test these

- **The menu's background arena is what makes the menu and Settings slow.** With the background set
  to None, GPU time was unchanged (menu 10.4-11.3 ms against 10.4-11.7, Settings 16.5-17.5 against
  15.5-19.8) and fragments per frame identical (~10.9 M). It costs CPU - main thread 5.8-9 ms
  against 9-10 - and the CPU was never the limit here.
  Scope: Xiaomi 2209116AG, release build, `MenuBackgroundKind.Bot` against `None`, 2026-09-24.

- **Settings drops frames because of the CPU** (layout, restyle, a large tree). CPU main p50 was
  11-12 ms in Settings against 9-10 in the menu, under budget in every window; GPU p50 was over it.
  Scope: same device and build. A slower CPU or a larger panel tree would have to be re-measured.

## Traps met on the way

- **A capture taken right after installing can be CPU-starved by the device itself.** The `rounded`
  run of the `--ui-clip` comparison had every core at 100% for its whole length, menu included, and
  ran at 30 fps with the CPU main thread at 19-28 ms; its numbers were discarded and the shipped rows
  above come from an earlier capture of the same style. Check `CPU n % Utilization` in the menu
  before trusting a capture.
