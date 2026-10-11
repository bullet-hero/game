# Error reporting and the player-facing log

Split out of `Assets/Code/Services/Root/Services/CLAUDE.md`, which keeps the summary and links here.

Two app-wide buffers in `Services.Root` (`Services/ErrorReportService.cs`, `Services/UserLogger.cs`),
kept apart on purpose: `ErrorReportService` catches every
failure for the error screen, `UserLogger` is what the game deliberately tells the player. Neither is
`BH.Shared.Logging.BHLogger`, the dev/Editor-facing logger every other line of code uses.

## `ErrorReportService`

- **Registered FIRST in `RootScope`** for eager exception-hook wiring: its hooks must be in place
  before any other container member's `Initialize`/`Start` gets a chance to throw
  (`Docs/Architecture/COMPOSITION.md`).
- **Hooks three sources**: `Application.logMessageReceived` (`LogType.Exception`),
  `AppDomain.CurrentDomain.UnhandledException` (marshalled onto the captured `SynchronizationContext`
  since it is not guaranteed main-thread), and `UniTaskScheduler.UnobservedTaskException`.
- **Keeps its own rolling `CircularBuffer<string>` of every log line since launch** (capped by
  `UserLoggerSettings.MaxReportEntries`) - separate from `UserLogger`'s buffer, which only fills from
  explicit `Debug`/`Info`/`Warn`/... calls and stays empty outside `GameEditor`.
- **Publishes `Models/ErrorReport.cs`** (`ErrorSource` enum: Exception/UnhandledException/
  UnobservedTaskException, plus `Message`/`StackTrace`/`Time`/`FullText`) via `OnError` (UniRx
  `Subject`) for `ErrorView` to show.

## `ErrorView`

`Views/ErrorView.cs` - the crash/error overlay, shown via `ErrorReportService.OnError`; lets the
player copy/save a report or open the reports folder. Registered once in
`RootScope.ConfigureSharedUI`, in the panel's `overlay-host`, so it draws above every screen. It
ignores a report whose panel is already gone (`Docs/Architecture/APP_QUIT.md`).

## `UserLogger`

- **The in-game (player-facing) log ring buffer** (`CircularBuffer<Entry>`, capacity from
  `UserLoggerSettings`), separate from `BH.Shared.Logging.BHLogger` - `UserLogger.Entry.GetNotifyText`
  internally calls `BHLogger.Log` too, so logging through `UserLogger` still reaches the Editor
  console.
- `OnLogged` (UniRx `Subject`) drives toast/notification UI; `GetEnumerator(startLimit)` gives a
  reverse (newest-first) enumerator for a "recent log" panel.
- **`Type` severities (Debug/Info/Warn/Error/Fatal/Trace) map to `_settings.Colors`/
  `_settings.Textures` by enum index** - keep the two arrays in sync with the enum if it ever changes.
