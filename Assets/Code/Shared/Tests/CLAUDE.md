# CLAUDE.md — Assets/Code/Shared/Tests

Read `Assets/Code/Shared/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `Tests/`

`Shared.Tests.asmdef`, EditMode/NUnit, `[InternalsVisibleTo("Shared.Tests")]` is declared in
`AssemblyInfo.cs` (so tests can reach `internal` members, e.g. `NativeFlattenedList.Data`/`SubLists`,
`NativeBlockAllocator.FreeBlocks`, `TimelineSegmentTree.Items`). One test file per production type
(`NativeFlattenedListTests`, `BHMathTests`, `StateMachineTests`, ...) — when adding a new
type/extension class to this folder, add its test file here following that 1:1 naming convention.
`CurveMath` and `SerializableGuid` don't have test files yet despite fitting the "plain data/math,
no Unity dependency" coverage priority in root CLAUDE.md's Testing section.
