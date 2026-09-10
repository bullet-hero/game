---
name: add-test-assembly
description: Set up a new test assembly for a layer that has none. Use when a test needs to live in an assembly that does not exist yet, when a Tests/ folder has no .asmdef, when a new PlayMode test assembly is needed, or when tests compile into a runtime assembly and drag NUnit into the build. Only the author creates .asmdef files, so this ends in an ask — but everything around the ask still gets done.
---

# Adding a test assembly

**Only the author creates or adds `.asmdef` files**, including `*.Tests` ones. Do not create one.

But the ask is not a reason to skip the work: write the test file in a local `Tests/` folder anyway,
put its `Metadata.cs` beside it, and hand the author a precise request.

## Why this ask BLOCKS rather than merely delays

**A `Tests/` folder without its own `.asmdef` compiles INTO the assembly above it**, which drags
NUnit into a runtime assembly and breaks the build. So the files can be written, but they must not be
left sitting in a folder that has no asmdef and no pending request.

## The full checklist, in order

1. **`.asmdef`** — the author adds it. `defineConstraints: ["UNITY_INCLUDE_TESTS"]`. For an EditMode
   assembly, `includePlatforms: ["Editor"]`.
2. **The AssemblyBuilder asset** in `Assets/Code/Architecture/` — reference changes go through the
   Unity Editor menu tool, never by hand-editing generated `.asmdef` GUID lists, so the two stay in
   sync.
3. **`Metadata.cs`** in the new `Tests/` folder — a verbatim copy of
   `Assets/Plugins/BulletHeroSDK/Tests/Metadata.cs` with the `namespace` changed and `Category.Self`
   set to that namespace minus the trailing `.Tests`. See `.claude/rules/tests.md`.
4. **Register the folder in `AsyncDisciplineTests.TestRoots`** — otherwise the project-wide async
   discipline check silently does not cover the new assembly.

## PlayMode

**Copying an EditMode asmdef to make a PlayMode one silently loses `[UnityTest]`.** A PlayMode
assembly needs the TestRunner reference and must not carry `includePlatforms: ["Editor"]`. Register
its folder in `AsyncDisciplineTests.TestRoots` too.

## Which layers already have one, and which need none

See `.claude/rules/tests.md`. `Core.Editor` and `Services.Editor` are already reachable from existing
test assemblies; `Specifics.Android` / `Specifics.Steam` cannot be tested at all. Only
`Shared.Editor` is genuinely uncovered.

## After the asmdef exists

**A new `.cs` may never join it** — `assetType Unknown`, zero compile errors, `total: 0` from the
runner. Rename the file to force the import, and confirm the total test count moved by exactly the
number of cases added.
