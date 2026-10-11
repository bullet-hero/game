# Window, display and frame pacing

How the player's display settings (`UserSettings.Graphics.Display`) reach the engine. `SettingsApplier`
owns WHEN a setting is applied; `DisplayApplier` owns the window, the render scale and vsync;
`WindowSizeRecorder` writes the window back into the settings when the player moves it.

## One owner per resource

- **`DisplayApplier` is the only writer of the URP asset's render scale.** It composes two values:
  `LevelPlayerSettings` says what this class of device can take (a phone is authored lower), the
  player's setting says what they want on top. They multiply, so the shipped default (1.0) changes
  nothing. `UniversalRP.asset` keeps `m_RenderScale` at 1 (one shared file for every platform, while
  `LevelPlayerSettings` is the per-device asset), and the resolved value is written into the live asset
  once at boot. Two independent writers of one shared project asset desync.
- **Window mode and resolution are never restored on dispose**, unlike the render scale: the render
  scale is a project asset whose mutation outlives Play mode in the Editor, while the window is the
  player's own. Both are desktop-only (`DisplayModeUtils.HonoursWindowSettings` is the one place that
  is decided).
- **`DisplayModeUtils` is the one place the SDK's `WindowMode` becomes `UnityEngine.FullScreenMode`**,
  written as a switch rather than a cast even though the values line up, because a cast is a silent
  dependency on an enum this project does not own.
- **Vsync is written on every platform.** Unity ignores `vSyncCount` on Android and iOS, so a phone
  reads the player's Off default and nothing happens; making the write desktop-only would leave
  whatever `QualitySettings` ships with. Vsync outranks the framerate policy: `targetFrameRate` is
  ignored whenever `vSyncCount` is non-zero. The settings screen disables those rows rather than
  letting them lie; the cap is `SettingsApplier`'s write, vsync is `DisplayApplier`'s.

## The window is compared against the window

- `resizableWindow` and `allowFullscreenSwitch` are on in ProjectSettings, so the player moves the
  window without asking (a corner drag, Alt+Enter). A cache of our own writes then describes a window
  that no longer exists, and re-applying the same setting did nothing. The comparison is therefore
  against `Screen`.
- The memory of our own request is still kept, for a write that does not LAND: `Screen` reports the old
  size until the frame after `SetResolution`, and the Editor ignores the call. A request is repeated
  only once the window has actually MOVED since it was made, hence two triples (what was asked, what
  the window looked like when asked), captured in `Remember` before the call lands.
- **`SettingsApplier` pushes the display on CHANGE only, never at boot.** `IInitializable` runs before
  `RootEntryPoint.LoadSettings`, so a boot push would carry the model's defaults (full screen at the
  display's size). `Screen.SetResolution` lands at the END of the frame and `Screen.*` reports the old
  window until then, so that write was still in flight when the real settings arrived; the applier
  compared against a window that had not moved, did nothing, and the queued full screen won. The same
  holds for the render scale, which `DisplayApplier` owns outright (two writers of one shared URP asset
  desync). Other pushes at boot (anti-aliasing) are harmless: each compares before it writes.
- **`DisplayApplier.WriteRevision` bumps on every window write.** Its one reader is
  `WindowSizeRecorder`, which must tell a window the player moved from one the applier just moved:
  the call lands a frame later, and a reader comparing sizes alone stores our own write as a choice
  (leaving full screen once taught the game that the player's window was the size of their display).

## `WindowSizeRecorder`: a dragged window is a choice

- **It writes the SETTING, never the window** (`DisplayApplier` is the only writer of `Screen`, as with
  `FullscreenToggleService`). The value it writes is by construction what the window already measures, so
  the apply after `OnSettingsChanged` takes its early exit and never calls `Screen.SetResolution`.
- **Three gates.** Platform: `DisplayModeUtils.HonoursWindowSettings` (a phone's one window is the screen;
  without it every rotation would be saved). Mode, read off the ENGINE: only a window has a size the player
  owns; a MAXIMIZED window counts as Windowed (no maximized member in the setting) because maximizing is
  how a player asks for a work-area-sized window. Stillness: a corner drag changes the size every frame.
- **It never writes the mode.** A mode switch is in flight for several frames during which the engine
  reports Windowed, so a recorder writing modes would cancel the F11 the player just pressed.
- **It ignores its own side of the conversation:** `DisplayApplier.WriteRevision` moves on every
  `SetResolution` and resets the stillness timer (see above).

## A mode that covers the display uses the display's resolution

The stored resolution pair describes a WINDOW. A mode that covers the display
(`DisplayModeUtils.CoversDisplay`) has no window to describe, so `ResolveSize` asks the mode first and
the authored size second. Reading `Screen.width` there asked for a small backbuffer stretched over
the display; reading the authored pair did the same on purpose, which left F11 on a letterboxed
640x480. Fewer pixels on a full screen is the render scale's question. A display reporting nothing
(mid mode switch) must not become a 0x0 request: the window's own size is the fallback.

## F11 writes the setting, never `Screen.fullScreen`

`FullscreenToggleService` is app-wide (the window outlives every screen swap) and subscribes only where
`DisplayModeUtils.HonoursWindowSettings` holds, once at `Initialize`: a phone has one window, and on
WebGL the browser owns F11. Nothing listens there, so the shortcut is not "bound and silently inert".

It changes the setting because `DisplayApplier` compares what it is asked for against what the window
IS: a poke at the engine behind its back would be undone by the next unrelated settings change. The
toggle is then exactly the dropdown's gesture, and the choice is saved like one.

It remembers both sides in memory only (a gesture in progress, not a preference), so F11 twice returns
the player to where they started: ExclusiveFullScreen back to ExclusiveFullScreen, a maximised window
back to maximised. Both sides are written on every press, so a mode picked from the dropdown between
two presses is what F11 returns to. The decision is static, out of the engine, so it is testable
without a window.
