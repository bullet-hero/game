# CLAUDE.md - `Assets/Code/GameEditor/Tests`

Read `Assets/Code/GameEditor/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.

`GameEditor.Tests.asmdef` is a structured EditMode test assembly alongside `Shared.Tests`/`Core.Tests`;
which tests to run is `Docs/TESTING.md`.

## Invariants

- **A test operation must stay constructible with no arguments**: `OperationPool`'s static constructor
  `Activator.CreateInstance`s every non-abstract `LevelEditorOperation` in the AppDomain, stand-ins
  included.
- **A `Prefab` as `TargetScope` skips the `LevelState` writes**, so the model half runs with no native
  collections; a plain `TestScope` stands in where the point is the absence of a parent object.
- **`GameEditor.Tests.asmdef` carries `Newtonsoft.Json.dll` in `precompiledReferences`** (it sets
  `overrideReferences: true`) - the Raw codec fixtures cannot name `JsonSerializer` without it.
- Raw fixtures run against the real model types, never stand-ins; three of them are contracts (an
  out-of-range value is written **unchanged**, a failed parse leaves the model **untouched**, editing the
  head enum **swaps the variant**) - a "hardening" clamp is what the first one refuses.

## Coverage priority

The sorted-list/native-collection helpers in `Base/` and any new plain math/data logic are the
highest-value target (no Unity dependency, pure logic); concrete `OpXxx` leaves are mostly thin glue,
lower priority unless they carry nontrivial logic of their own (`OpLevelObjectParent`'s depth check,
`KeyframeOperation`'s Move-skip check).

## Docs

- `Docs/TESTING-LOCKS.md`, "`GameEditor.Tests`" - what each fixture pins.
- `Docs/Architecture/LEVEL_OPERATIONS.md`, "Testing operations" - the harness, the round-trip sweep, the
  creation contract.
- `Docs/Editor/RAW_TAB.md`, "What the tests pin" - the Raw fixtures.
