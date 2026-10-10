# Testing

Writing a test is `.claude/rules/tests.md`, which loads when you touch a test file. This file is
about choosing a run. Whether you may run tests at all, and through what, is **rule 7** -
`.claude/rules/mcp-usage.md`.

**Which tests to run is decided by what the session is DOING**, which no file-touch predicts - that
is why the choice is a document of its own rather than a line in a rule that loads with a file.

**There are FOUR modes** - not picked per task by judgment, and not by how risky the change feels.
Picking by feel is how a session ends up either running the whole suite after every edit (and then,
when that costs minutes, running nothing at all) or shipping a task having exercised one assembly.

| Mode | Scope | Taken when |
|---|---|---|
| **Pinpoint** | only the tests this session itself wrote or edited | while writing code - every iteration |
| **Pinpoint assemblies** | every test in the assemblies those tests live in, minus `5_extreme` | the final run of a task |
| **Broad** | every project assembly, minus `5_extreme` | by necessity, on Claude's own call |
| **Everything** | every assembly, every difficulty | ONLY with the author's explicit permission |

**Pinpoint** is `test_names` and nothing else - a fixture name is usually the right granularity:

```
run_tests(mode: "EditMode", test_names: ["BH.SDK.Tests.FrameSpanTests"])
```

**Pinpoint assemblies** is those tests' own assemblies at every difficulty but the last:

```
run_tests(mode: "EditMode",
  assembly_names: ["Core.Tests", "..."],
  category_names: ["1_very_easy", "2_easy", "3_normal", "4_hard"])
```

`run_tests` has no exclude parameter, so "everything but extreme" is spelled by listing the other four
categories. **`5_extreme` stays out even here - unless the session WROTE one**, in which case that
test is pinpoint work and runs by `test_names` whatever its category says.

**Broad** is the same category list over all eleven EditMode project assemblies - the ones whose
`Self` category is `BH.`-prefixed, which is the same set expressed as a layer filter instead of an
assembly one. Take it when a change plausibly reaches past the assemblies it was made in: a model, a
rule, a shared service, an SDK contract. That call is Claude's and needs no permission, only a reason
to state.

**Everything** - every assembly at every difficulty, `Services.Game.Tests` included - is the author's
to ask for. **That assembly is on no other mode's list on purpose**: it is PlayMode, every case is
`5_extreme`, one run plays whole levels end to end, and it belongs in a ParrelSync clone with
`Assets/Code/Services/Game/Tests/README.md` read first.

**`5_extreme` on its own is Claude's to run without asking** - by necessity, never by routine. A
change to SDK serialization, crypto or packaging, or to `Core`'s
file/envelope/backup services, is a change to exactly what those fixtures cover.

The two filter kinds **AND** across each other and **OR** within one, and both are needed:
`assembly_names` alone drags the heavy tests back in, `category_names` alone pulls the vendored
packages in. Fixed overhead per run is a couple of seconds, so narrowing is nearly free.

Everything under `vertoker.*` stays out of every routine run: vendored packages with their own repos
and release cycles, stable, and they don't change when project code changes. Run that package's
assembly on its own when its own code was touched.

**Goal**: most of the codebase should end up covered. Whenever a change can reasonably be tested,
write the tests in the corresponding assembly.

## When the Editor is not there

`unity-mcp` answers only while an Editor is running and connected, and a session often starts without
one. The SDK does not need it: `BH.SDK.csproj` builds and tests headless.

```sh
dotnet test Assets/Plugins/BH.SDK/Tests/BH.SDK.Tests.csproj
```

**The TEST project, not the library one.** `dotnet test BH.SDK.csproj` restores, prints nothing else
and **exits 0** - that project is a library and carries no test SDK, so "no tests ran" is
indistinguishable from "everything passed" at the shell. Measured on 2026-09-17: the real command runs
the whole SDK suite in seconds, the wrong one is two lines of restore output.

That covers the format, serialization and validation - everything whose
correctness is pure C#. Nothing that touches Unity types, assets, the panel or PlayMode can be
answered this way, and no headless run substitutes for the modes above when an Editor is available.

## Async EditMode tests

EditMode runs on the main thread, the only one Unity posts continuations to, so blocking on a task
deadlocks the Editor: async cases are `[UnityTest]` + `ToCoroutine`, and `AsyncDisciplineTests` bans
the blocking forms in the test sources.

Why particular fixtures are shaped as they are - harness limits, what each lock pins - is
`Docs/TESTING-LOCKS.md`.

## What the suite does not answer

Whether it *looks* right, *feels* right, or holds up in Play mode. That stays with the author, which
is why a task ends with concrete manual steps - which screen, which click, what output confirms it.
