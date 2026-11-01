---
name: add-test-assembly
description: Use when tests need an assembly that does not exist, a Tests/ folder lacks .asmdef, a new PlayMode assembly is needed, or tests drag NUnit into a runtime assembly. Assembly creation remains author-only.
---

# Adding a test assembly

**Only the author creates or adds `.asmdef` files**, including `*.Tests` ones. Do not create one.

Prepare the test source and its `Metadata.cs` as reviewable drafts **outside `Assets/` and any
Unity-imported package source roots**. Record the intended `Tests/` destination and namespace, and
hand the author a precise assembly request. Keep both draft files outside Unity's compilation tree
until the author creates the target `.asmdef` and its test-framework references are ready.

## Why this ask BLOCKS rather than merely delays

**A `Tests/` folder without its own `.asmdef` compiles INTO the assembly above it**, which drags
NUnit into a runtime assembly and breaks the build. A pending request does not stop compilation.
Do not place draft NUnit source or `Metadata.cs` in that folder before its test assembly exists.
Continue independent work from the reviewable drafts outside the imported asset roots.

## The full checklist, in order

1. **`.asmdef`** - the author adds it. `defineConstraints: ["UNITY_INCLUDE_TESTS"]`. For an EditMode
   assembly, `includePlatforms: ["Editor"]`.
2. **The AssemblyBuilder asset** in `Assets/Code/Architecture/` - reference changes go through the
   Unity Editor menu tool, never by hand-editing generated `.asmdef` GUID lists, so the two stay in
   sync.
3. **`Metadata.cs`** in the new `Tests/` folder - a verbatim copy of
   `Assets/Plugins/BH.SDK/Tests/Metadata.cs` with the `namespace` changed and `Category.Self`
   set to that namespace minus the trailing `.Tests`. Only after steps 1-2 are complete, place
   `Metadata.cs` first, then the drafted test source in the intended folder. Every test retains its
   three metadata attributes. See `Docs/AgentRules/tests.md`.
4. **Register the folder in `AsyncDisciplineTests.TestRoots`** - otherwise the project-wide async
   discipline check silently does not cover the new assembly.

## PlayMode

**Copying an EditMode asmdef to make a PlayMode one silently loses `[UnityTest]`.** A PlayMode
assembly needs the TestRunner reference and must not carry `includePlatforms: ["Editor"]`. Register
its folder in `AsyncDisciplineTests.TestRoots` too.

## Which layers already have one, and which need none

See `Docs/AgentRules/tests.md`. `Core.Editor` and `Services.Editor` are already reachable from existing
test assemblies; `Specifics.Android` / `Specifics.Steam` cannot be tested at all. Only
`Shared.Editor` is genuinely uncovered.

## After the asmdef exists

After landing the drafts, follow `Docs/TESTING.md` for authorized import/compile and live-domain
checks. Confirm the expected fixtures are discovered, run Pinpoint for the new tests and the required
final Pinpoint assemblies check, and report the actual results. Assembly creation and Unity Editor
mutation permissions remain separate; this skill grants neither.

**A new `.cs` may never join it** - `assetType Unknown`, zero compile errors, `total: 0` from the
runner. Force the import through the authorized workflow, including a rename if necessary, and
confirm the total test count moved by exactly the number of cases added.
