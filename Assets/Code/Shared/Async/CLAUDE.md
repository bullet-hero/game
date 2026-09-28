# CLAUDE.md - Assets/Code/Shared/Async

Read `Assets/Code/Shared/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `Async/`

- **`AsyncRunner`** / **`AsyncRunner<T1..T4>`** - debounce/cancel-and-restart wrapper around a
  `Func<..., CancellationToken, UniTask>`. `CallAsync()`/`CallTaskAsync()` cancel any in-flight call
  first, then optionally wait `delay` seconds before invoking - this is the standard pattern for
  "debounced text field commit" across `Services.*` (see `GameEditorSettings.Interface.DirtyFieldDelay` usage in
  `Services.GameEditor`). `OperationCanceledException` from the cancel is swallowed intentionally.
