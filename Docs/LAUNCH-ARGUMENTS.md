# Launch arguments

How a client is told what to open. The reasoning behind the rules is in root `CLAUDE.md`,
"Launch arguments".

## Arguments

| Argument | Value | Meaning |
|---|---|---|
| `--menu` | — | Main menu. Same as passing nothing. |
| `--editor` | — | Level editor. |
| `--game` | — | Play the level `--level` names, skipping its screen. |
| `--settings` | tab name, optional | The menu, with the settings screen opened over it. |
| `--level` | LevelId, or a path to a level folder | Which level. |
| `--speed` | `(0, 2]` | Playback speed. |
| `--lives` | `[0, 16]` | Lives. `0` = immortality. |
| `--seed` | `0` or a positive int | Pins randomness. `0` = unpinned. |
| `--bot` | `none`, `reflex`, `warm` | Which bot plays. |
| `--checkpoints` / `--no-checkpoints` | — | Whether a death rewinds to a checkpoint. |
| `--autosave` | `on`, `off` | Forces the editor's autosave for this process. Absent = the user's setting. |
| `--suppress-game-saves` | — | The game writes none of its own saves - `settings.json`, global and per-level statistics - for this process. Level work, autosave and backups still write. |
| `--frame-stats` | — | Log a frame-time summary per screen and per top view to the player log / logcat, with GPU and CPU time. Measuring only. |

`--settings` names one of `general`, `audio`, `controls`, `keybindings`, `graphics`,
`interface`, `game-editor`, `profile`, `other` — or nothing, which keeps the page the screen was
last left on. A name nothing matches is dropped with a warning and the screen still opens.

`--key value` and `--key=value` both work. Keys are case-insensitive. Numbers are read
locale-independently (`--speed 1.5`, never `1,5`). Quote a value containing spaces.

Exactly one screen argument. The five run options apply to `--game` only.

`--autosave` is **not** a run option and is exempt from that rule: the others override a control the
player is standing in front of on the level screen, while this one overrides a saved setting no
screen on the way to the editor shows. It overrides for the process and never writes the setting
back, so a session launched with `--autosave off` leaves the author's own tick box untouched. The
Game Editor tab shows the forced value on that tick box, disabled, and says the argument set it.

`--suppress-game-saves` is exempt for the same reason, and with every screen argument: it answers the
process, not a launch screen. It is a flag rather than a value - there is no "force it off", since off
is what every launch without it is - and it is never written anywhere, including `settings.json`.
Nothing in the game can lift it: the Settings → Other toggle shows on and disabled, and the startup
question about newer saves hides its "Overwrite data" button, since the mode could not be left.

`--frame-stats` is a measuring switch and is exempt like the two above: it answers the process, so
the editor and the game can be compared inside one session. A line reads
`[frame-stats] <screen> #<n> view <top view> t=<seconds>s dur=<seconds>s: n, avg (fps), p50, p95, p99, max, >20 ms count (%), >33.4 ms count | gpu p50 p95 ms, cpu main p50
p95 ms` - the median is where a frame usually lands, the tail and the two counts are what "it feels
torn" means in numbers, and the GPU/CPU pair says which side is late (`FrameTimingManager`; zeroes on
a device that reports none). A line ends when the view on top of the ViewManager stack changes or
after 30 s; a view that stayed under 30 frames gets no line of its own. The first 3 s of a screen are
not counted.

Two more measuring switches existed for one investigation each and are gone: `--camera-path`
(`Docs/Issues/CAMERA_LETTERBOX_HISTORY.md`) and `--ui-clip` (`Docs/Issues/UI_FILL_HISTORY.md`).
Those records carry what they measured; reproducing a run means reintroducing the switch.

## Combinations

| Command | Result |
|---|---|
| *(nothing)* / `--menu` | The menu. |
| `--editor` | The editor, no level open. |
| `--settings` | The menu, settings open on the page it was last left on. |
| `--settings graphics` | The same, opened on the Graphics page. |
| `--level X` | The menu, on level X's screen, waiting for Play. |
| `--level X --game` | Level X, playing. |
| `--level X --editor` | The editor, with level X open. |
| `--game` without `--level` | The menu + a warning. |
| `--menu --editor` | The menu + a warning. |
| `--speed 2` without `--game` | Ignored + a warning. |
| `--editor --autosave off` | The editor, autosave disarmed for this process only. |
| `--autosave maybe` | Ignored + a warning; the setting still decides. |
| `--suppress-game-saves` | The menu; nothing the game saves of its own reaches the disk this session. |
| `--level X --game --suppress-game-saves` | Level X, playing, and the run leaves no statistics behind. |
| `--editor --suppress-game-saves` | The editor; level saves, autosave and backups still write, settings and statistics do not. |

```
BulletHero.exe --editor
BulletHero.exe --level 5f2b0e6a-1c3d-4b5e-8a9f-0d1e2f3a4b5c --game --lives 1 --speed 1.5
BulletHero.exe --level "C:\Users\me\AppData\LocalLow\BH\levels\Volcano" --editor
```

## Rules worth knowing

- **Nothing here can stop the boot.** An unusable argument is dropped, logged, and the client opens
  its usual screen.
- **`--settings` is not a scope.** Settings is an overlay, so it boots exactly what `--menu` boots
  and the menu opens it over whatever it has just put up — the start menu, or the browser a
  `--level` asked for. It is spent once, so walking back into the menu later does not reopen it.
- **A tab is named, never numbered.** The names come from `SettingsTab`'s own members, so a page
  added to the settings screen is addressable without a second list to update.
- **Unknown arguments are ignored.** The game reads `--` only; Unity's own `-screen-width` and a
  launcher's own tokens pass through untouched. Use Unity's arguments for resolution and fullscreen.
- **A level is named by its LevelId or its folder, never by its title.** A target that parses as a
  Guid is treated as an id and nothing else.
- **No passphrase is ever an argument.** A protected level asks on screen and plays once answered.
- **Nothing here can produce a run a player could not set up by hand.** The arguments seed the level
  screen's own controls and then press its Play, so there is one launch path and not two. A
  command-line run **is** a `LaunchSource.Menu` run and records statistics like any other.
- **Android has no command line; the arguments ride in the intent's `bh` string extra** and are split
  exactly like a typed line. iOS has neither, and its list is empty.

## On an Android device

```
adb shell "am start -S -n com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity -e bh '--frame-stats --editor'"
adb logcat -s Unity | findstr frame-stats
```

**The whole `am start` goes in one pair of double quotes, the extra's value in single quotes.**
`adb shell` joins its arguments into one line for the device's `sh`, so quotes cmd consumed never
arrive: the extra would hold only the first token and the rest would reach `am` as its own options.
A `<placeholder>` typed literally is read by that `sh` as a redirection.

`-S` stops a running instance first - the arguments are read once, at boot, so an intent delivered to
a live process changes nothing. The extra is `bh` rather than Unity's own `unity`, which is the
engine's and carries its single-dash switches. `Specifics.Android`'s `AndroidLaunchArgsInstaller`
reads it through `LaunchArgsResolver.PlatformArgs`; a failure to read it is logged and the boot goes
on with no arguments.

## In the Unity Editor

The process's own command line is not read — it describes Unity. Play mode reads
`Assets/Settings/Editor/LaunchArgsScriptable.asset` instead: one toggle, one line of arguments.
Off (the default) means Play mode behaves as an ordinary launch.

Create a new one with `Assets > Create > Game > Editor > LaunchArgsScriptable`. There must be
exactly one such asset in the project; nothing references it, so do not point a scene at it.

## Code

- `Services.Shared/Launch/` — `LaunchScreen`, `LaunchArgs`, `LaunchArgsParser`,
  `LaunchTargetMatcher`, `LaunchArgsResolver`. Tests: `Services.Shared.Tests`'
  `LaunchArgsParserTests`, `LaunchTargetMatcherTests`.
- `Services.Shared/UI/SettingsTab.cs` — the tabs and their names. Its ordinals are the settings
  screen's authored page order, pinned by `Services.Root.Tests`' `SettingsTabLayoutTests`.
- `Services.Root/Services/LaunchArgsService.cs` — reads the line once, hands out each request once.
- `Services.Editor/Launch/` — the override asset and its resolver.
- `Specifics.Android/AndroidLaunchArgsInstaller.cs` — the intent extra, installed into
  `LaunchArgsResolver.PlatformArgs`.
- `Services.Root/Services/FrameStatsReporter.cs` (registered per screen by `RootChildLifetimeScope`)
  and `Shared/Utils/FrameTimeSummary.cs` — `--frame-stats`.

The boot picks only the first screen (`ScopeManager.Boot(key)`); the level browser that opens is what
resolves `--level` and spends the request. Turning `--level` into a level means scanning every
source, reading metadata and possibly unlocking it, and both level browsers already do all three.

`LaunchArgsResolver` is the seam that keeps the Editor from reading Unity's own command line, and it
is deliberately the same shape `BuildSpecResolver` already uses for build specifications. An
unrecognized `--` token is reported rather than dropped in silence, the same discipline
`KeybindingsService` keeps for a key name nothing recognizes: every failure degrades toward the
shipped default.
