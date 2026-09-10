# CLAUDE.md — Assets/Code/Shared/Progress

Read `Assets/Code/Shared/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `Progress/`

`ILoadingProgress`, `LoadingStage`, `NullLoadingProgress` — **the contract lives here, the
implementation does not**, and the split is forced rather than stylistic: the `Reading` and
`Validating` stages are born in `Core`'s `LevelLoaderService`, and `Core` cannot reference
`Services.Shared` because the layers run bottom-up. So the two members `Core` actually needs sit in
the assembly everything already references, while the state a screen reads back lives up in
`Services.Shared`'s `LoadingScreenService`.

- **Reporting is ADVISORY**: it never blocks, never throws, and a caller with no screen behind it is
  a no-op (`NullLoadingProgress`). That is what lets `Core` report unconditionally without knowing
  whether anything is listening.
- **A stage is named after what the PLAYER is waiting for**, not after the method that happens to be
  running.
- **A percentage is the exception, not the rule.** Every stage but one is a single sweep over the
  whole level with no honest halfway point, so a bar over it would either lie or tick once per stage
  — which is what the stage name already says, in words. A stage may OFFER a number; every other
  one declines by never calling.
