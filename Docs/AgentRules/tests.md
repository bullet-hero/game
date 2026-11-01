---
paths:
  - "**/Tests/**/*.cs"
  - "**/Tests/*.cs"
---

# Writing a test

**Which tests to RUN and in what mode is in the root `AGENTS.md`** - that is a fact about a phase of
work, not about a file, so it cannot live here. This file is about writing one.

## Every test carries its three attributes - no exceptions

This is a generation-time requirement, not a cleanup pass. A test missing any of the three is
unfinished work, same as one that does not compile.

```csharp
[Test]
[Author(Metadata.Author.Vertoker)]
[Category(Metadata.Category.Self)]
[Category(Metadata.Category.Normal)]
public void Foo_DoesBar() { }
```

- `[Author(Metadata.Author.Vertoker)]` - authorship, identical on every test.
- `[Category(Metadata.Category.Self)]` - which layer the test belongs to, so one filter can select or
  exclude a whole assembly's worth.
- `[Category(Metadata.Category.<difficulty>)]` - exactly one difficulty, never two, never none.

The test attribute(s) stay on top; the three metadata attributes sit directly above the signature.
Parameterized tests get one set for the whole method, not one per `[TestCase]`.

**A parameterized method carries `[TestCase]` ALONE - never `[Test]` as well.** NUnit reads the bare
`[Test]` as a case with no arguments and errors on the method, so the two together do not merely read
oddly, they fail to run. `Services.Shared.Tests`' `AvatarDashInvulnerabilityTests` is the shape to
copy.

## Every `Tests/` folder owns a `Metadata.cs`

A verbatim copy of `Assets/Plugins/BH.SDK/Tests/Metadata.cs`; only two things change - the
`namespace`, and `Category.Self`, which is that namespace minus the trailing `.Tests`
(`BH.Shared.Tests` → `"BH.Shared"`, `BH.Services.GameEditor.Tests` → `"BH.Services.GameEditor"`). The
formula is restated as a comment in the file itself; keep it there.

A new test folder gets its `Metadata.cs` **before** its first test, not after.

## Difficulty scale - runtime cost first, setup weight second

| Category | What lands here |
|---|---|
| `VeryEasy` | Pure arithmetic/struct logic. No allocation, no Unity objects, microseconds. |
| `Easy` | A handful of asserts over small managed objects or one small native collection. |
| `Normal` | Native collections with an `Allocator`, `GameObject`/UI Toolkit elements, editor operations, loops over dozens of items. |
| `Hard` | Defragment/growth paths, randomized or invariant-sweeping runs, disk IO, whole-model serialization or validation. |
| `Extreme` | Stress runs over thousands of elements, a full `Level` round trip, or anything a corpus drives. |

Judge per test, not per file - a randomized stress case inside an otherwise `Easy` fixture is `Hard`
on its own.

**`Extreme` is also a MEASURED threshold: over five seconds is `Extreme`, whatever the test looks
like.** The categories are this project's only mechanism for keeping a slow test out of a fast lane,
so the line has to be a number rather than a judgment. A test that crosses it gets promoted even when
nothing about it reads as stressful, and a fixture whose cases sit either side of the line splits
across two categories. Measure before promoting: `run_tests(include_details: true)` reports
`durationSeconds` per test.

The difficulty constants carry an ordinal prefix in their *string* value (`VeryEasy = "1_very_easy"`
… `Extreme = "5_extreme"`) purely so the Test Runner's category dropdown lists them cheapest-first
instead of alphabetically. Code always refers to them by member name (`Metadata.Category.Hard`),
never by the literal - the prefix only matters where the raw string surfaces, i.e. a category filter.

**Categories are the only mechanism used to mark heavy tests.** `[Explicit]`, `[Ignore]` and
`[ConditionalIgnore]` are deliberately not used - a test that never runs rots silently, whereas a
categorized one stays in the suite and is merely filtered out of the narrower run modes.

Filtering: the Test Runner's category dropdown; in batch mode
`-testCategory "4_hard"` or `-testCategory "!5_extreme"`; over MCP
`run_tests(category_names: [...])` - include-only, it has no exclude parameter.

## Where a test goes

Put it in that assembly's own `*/Tests/` directory. The project-owned assemblies, all NUnit and all
`defineConstraints: UNITY_INCLUDE_TESTS`:

`Shared.Tests` · `Core.Tests` · `GamePlayer.Tests` · `GameEditor.Tests` · `Services.Shared.Tests` ·
`Services.GameEditor.Tests` · `Services.Root.Tests` · `Services.Menu.Tests` ·
`Specifics.Shared.Tests` · `BH.SDK.Tests` · `BH.SDK.UnityExtensions.Tests` - all **EditMode**.

`Services.Game.Tests` is the one **PlayMode** assembly - the bot corpus; read
`Assets/Code/Services/Game/Tests/README.md` first.

Where each `*.Tests.asmdef` lives:

| Assembly | Folder |
|---|---|
| `Shared.Tests.asmdef` | `Assets/Code/Shared/Tests` |
| `Core.Tests.asmdef` | `Assets/Code/Core/Tests` |
| `GamePlayer.Tests.asmdef` | `Assets/Code/GamePlayer/Tests` |
| `GameEditor.Tests.asmdef` | `Assets/Code/GameEditor/Tests` |
| `Services.Shared.Tests.asmdef` | `Assets/Code/Services/Shared/Tests` |
| `Services.GameEditor.Tests.asmdef` | `Assets/Code/Services/GameEditor/Tests` |
| `Services.Root.Tests.asmdef` | `Assets/Code/Services/Root/Tests` |
| `Services.Menu.Tests.asmdef` | `Assets/Code/Services/Menu/Tests` |
| `Specifics.Shared.Tests.asmdef` | `Assets/Code/Specifics/Shared/Tests` |
| `BH.SDK.Tests.asmdef` | `Assets/Plugins/BH.SDK/Tests` |
| `BH.SDK.UnityExtensions.Tests.asmdef` | `Assets/Plugins/BH.SDK/UnityExtensions/Tests` |
| `Services.Game.Tests.asmdef` (PlayMode) | `Assets/Code/Services/Game/Tests` |

Submodule plugins ship their own: `vertoker.UnityIntervalTree.Tests`,
`vertoker.CollisionDetection2D.Tests`. `Assets/Code/Test/` is ad-hoc manual/PlayMode scripts with no
asmdef, compiled into the default assembly - not an automated suite.

**Some assemblies have no test project, and all but one need none**: `Core.Editor` is already referenced by
`Core.Tests` and `Services.Editor` by `Services.Shared.Tests`, so their tests go there;
`Specifics.Android` / `Specifics.Steam` cannot be tested at all (live client and JNI - their pure
halves are in `Specifics.Shared.Tests`). Only `Shared.Editor` (its `PropertyDrawer`s) is reachable
from nothing.

If the target test assembly does not exist yet, prepare the test source and `Metadata.cs` as
reviewable drafts **outside `Assets/` and any Unity-imported package source roots**. **Only the
author creates `.asmdef` files**, so hand over a precise assembly request. A pending request does
not stop compilation: **a `Tests/` folder without its own `.asmdef` compiles INTO the assembly
above it**, which drags NUnit into a runtime assembly and breaks the build. Keep both draft files
outside the compilation tree until the author creates that assembly and its test-framework
references are ready. Then place `Metadata.cs` first, followed by the tests, and follow the
`add-test-assembly` skill's registration and verification checklist. Copying an EditMode asmdef to
make a PlayMode one silently loses `[UnityTest]`.

`Services.Shared.Tests` also carries the project-wide localization locks, which is worth knowing
before adding a reference to it: `LocalizationCoverageTests` reads files only,
`LocalizationTableTests` opens the string table and calls `Services.Editor`'s own audits.

## Coverage priority (soft, use judgment)

1. Data models, generic data collections, plain extensions/math - anything that does not touch Unity.
2. Jobs not tied to `Providers/` - Unity-touching but testable in isolation.
3. Services and operations (`Services.*`, `Core/Services`, `GameEditor` operations).
4. Everything else.

## Traps

- **A new `.cs` may never join its asmdef** - `assetType Unknown`, zero compile errors, `total: 0`.
  Rename the file to force the import.
- **If the total test count did not move, the run used a stale assembly.** Refresh before running.
- **Never edit a `.cs` during a corpus run** - the recompile kills the PlayMode run and the wreckage
  looks like unrelated failures.
