# Launch arguments

How a Bullet Hero client is told what to open before it opens anything. Written for whoever types
the line — an author testing a level, a Steam launch option, a shortcut on a desktop — and for
whoever adds an argument later.

## The rules

1. **We own `--` and nothing else.** Unity's own switches are single-dashed (`-screen-width`,
   `-batchmode`, `-force-vulkan`) and a launcher appends bare tokens starting with the path of the
   executable. Both arrive on every ordinary launch, so both are skipped in silence — and neither
   is reimplemented here. Ask Unity for a resolution, not us.
2. **An unrecognized `--` argument is ignored and logged, never fatal.** There is nobody else it
   could have been meant for, so it earns a line in the player log; it does not earn a game that
   refuses to start. Every refusal in this system leaves the client launching normally with that
   one argument dropped.
3. **Screen and target are two axes.** `--menu` / `--editor` / `--game` say *where*; `--level` says
   *what*. They compose (see the table), and neither implies the other.
4. **Run options belong to `--game` alone.** They are the same five choices the level screen
   offers, so nothing here can produce a run a player could not set up by hand.
5. **A passphrase is never an argument.** The process list is world-readable on every OS this
   ships to. A protected level asks on screen, as it always does, and plays once it is answered.
6. **Anything unusable degrades toward the ordinary launch.** Two screens at once, `--game` with
   nothing to play, a level nothing matches — all of them open the menu and say why in the log.

## What can be passed

| Argument | Value | Meaning |
|---|---|---|
| `--menu` | — | Open the main menu. The same as passing nothing. |
| `--editor` | — | Open the level editor. |
| `--game` | — | Play the level `--level` names, without stopping on its screen. |
| `--level` | LevelId, or a path to a level folder | Which level. |
| `--speed` | `(0, 2]` | Playback speed. Quantized to the level screen's own step. |
| `--lives` | `[0, 16]` | Lives. `0` is the immortality option. |
| `--seed` | `0` or a positive int | Pins the run's randomness. `0` means unpinned. |
| `--bot` | `none`, `reflex`, `warm` | Which bot plays. |
| `--checkpoints` / `--no-checkpoints` | — | Whether a death rewinds to the level's checkpoints. |

`--key value` and `--key=value` are both accepted, keys are case-insensitive, and every number is
read invariant of the machine's locale (`--speed 1.5`, never `1,5`). Quote a value with spaces in
it.

## What the combinations do

| Command | Result |
|---|---|
| *(nothing)* | The menu. |
| `--menu` | The menu. |
| `--editor` | The editor, with no level open. |
| `--level X` | The menu, on level X's own screen, waiting for Play. |
| `--level X --game` | Level X, playing. |
| `--level X --editor` | The editor, with level X open. |
| `--game` (no level) | The menu, plus a warning. |
| `--menu --editor` | The menu, plus a warning. |
| `--speed 2` (no `--game`) | Ignored, plus a warning — the level screen's own control is what the player sees. |

Examples:

```
BulletHero.exe --editor
BulletHero.exe --level 5f2b0e6a-1c3d-4b5e-8a9f-0d1e2f3a4b5c --game --lives 1 --speed 1.5
BulletHero.exe --level "C:\Users\me\AppData\LocalLow\BH\levels\Volcano" --editor
```

## What a level may be called

**A LevelId or a folder, and never a title.** An id survives renaming and moving the folder, which
is what makes it the level's real name; a folder is what a person can see and paste. A title is
localized, duplicated and edited, so "the first level with this name" would silently open the wrong
one.

A target that parses as a Guid is an id and is never also tried as a path. Paths are compared with
separators normalized, a trailing slash dropped, and case ignored.

## Where they come from, and where they do not

- **In a player**: the process's own command line, and nothing else.
- **In the Unity Editor**: an override asset (`LaunchArgsScriptable`, `Assets > Create > Game >
  Editor`), because `Environment.GetCommandLineArgs()` there describes *Unity* — and because
  editing one line and pressing Play is the loop this exists for. There must be exactly one such
  asset in the project, and it applies only while its own toggle is on. A project with none — every
  fresh clone — behaves as an ordinary launch.
- **On Android and iOS**: there is no command line. Nothing branches on the platform; the argument
  list simply comes back empty.

## Where the code is

- `Services.Shared/Launch/` — the pure half: `LaunchScreen`, `LaunchArgs`, `LaunchArgsParser`
  (including `Split`, which tokenizes the Editor override's single line), `LaunchTargetMatcher`,
  and `LaunchArgsResolver`, the seam the Editor answers through. Covered by
  `Services.Shared.Tests`' `LaunchArgsParserTests` and `LaunchTargetMatcherTests`.
- `Services.Root/Services/LaunchArgsService.cs` — reads the line once at boot, reports what it
  refused, and hands out each request exactly once.
- `Services.Editor/Launch/` — the override asset and the resolver that installs it.

**Resolving the target is a screen's job, not the boot's.** Turning `--level <something>` into a
level means scanning every source, reading metadata and possibly asking for a passphrase, and both
level browsers already do all three — so the boot only ever picks the first screen
(`ScopeManager.Boot`), and the browser that opens is what spends the request. The menu's browser
plays it; the editor's opens it for editing, through `EditorService` and its busy slot.
