# Testing

Writing a test is `Docs/AgentRules/tests.md`, with the applicable test folder's `AGENTS.md`. This file is
about choosing a run. Whether you may run tests at all, and through what, is **rule 7** -
`Docs/AgentRules/mcp-usage.md`.

**Which tests to run is decided by what the session is DOING**, which no file-touch predicts - that
is why the choice is a document of its own rather than a line in a rule that loads with a file.

**There are FOUR modes** - not picked per task by judgment, and not by how risky the change feels.
Picking by feel is how a session ends up either running the whole suite after every edit (and then,
when that costs minutes, running nothing at all) or shipping a task having exercised one assembly.

| Mode | Scope | Taken when |
|---|---|---|
| **Pinpoint** | only the tests this session itself wrote or edited | while writing code - every iteration |
| **Pinpoint assemblies** | every test in the assemblies those tests live in, minus `5_extreme` | the final run of a task |
| **Broad** | every project assembly, minus `5_extreme` | by necessity, on the agent's own call |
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
rule, a shared service, an SDK contract. That call is the agent's and needs no permission, only a reason
to state.

**Everything** - every assembly at every difficulty, `Services.Game.Tests` included - is the author's
to ask for. **That assembly is on no other mode's list on purpose**: it is PlayMode, every case is
`5_extreme`, one run plays whole levels end to end, and it belongs in a ParrelSync clone with
`Assets/Code/Services/Game/Tests/README.md` read first.

**`5_extreme` on its own is the agent's to run without asking** - by necessity, never by routine. A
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
dotnet build Assets/Plugins/BH.SDK/BH.SDK.csproj
dotnet test Assets/Plugins/BH.SDK/Tests/BH.SDK.Tests.csproj --filter "TestCategory!=5_extreme"
```

**The TEST project, not the library one.** `dotnet test BH.SDK.csproj` restores, prints nothing else
and **exits 0** - that project is a library and carries no test SDK, so "no tests ran" is
indistinguishable from "everything passed" at the shell. Measured on 2026-09-17: the real command runs
the whole SDK suite in seconds, the wrong one is two lines of restore output.

That covers the format, serialization and validation - everything whose
correctness is pure C#. Nothing that touches Unity types, assets, the panel or PlayMode can be
answered this way, and no headless run substitutes for the modes above when an Editor is available.

Run headless content-generating tests under a process memory guard: start `dotnet test`, monitor its
`testhost` child, and stop that child if it exceeds the chosen budget (the local incident used about
6 GB). A 2026-10-15 unbounded stress-generator input grew the testhost beyond 100 GB; a green exit
code cannot protect against a process that never reaches it. Bound generated content in the test
itself. Rider's index diagnostics are useful smoke checks, but do not prove a successful compile.

## Import, compilation and the live domain

For a new test assembly, use the `add-test-assembly` skill. Only the author creates its `.asmdef`.
Until it exists, keep proposed NUnit source outside the live `Assets` compilation tree; a `Tests/`
folder alone compiles into the runtime assembly above it. The handoff includes its AssemblyBuilder
asset, `Metadata.cs`, registration in `AsyncDisciplineTests.TestRoots`, and the TestRunner references
needed by a PlayMode assembly. After an authorized Build All, inspect every project `.asmdef` diff,
not just the intended one: the tool rewrites references for every writable builder. Fix graph drift
in the builder assets through the authorized workflow. Public parents propagate to descendants;
private parents apply only to the builder itself.

Before the first Unity MCP operation, confirm the project through `mcpforunity://instances`. Recheck
after reconnects and before a write: the selected instance can change. An empty answer for a known
asset is also a reason to verify routing. Mutation permission remains governed by rule 7.

After an external `.cs` edit, request refresh/compile only through the authorized workflow, then
inspect `mcpforunity://editor/state`: compilation and pending reload must be finished. When a domain
reload was requested, its timestamp must advance past the request. A refresh returning `idle`, a
sleep, or a green test run alone does not prove that new code was loaded. Compare the edited source
and `Library/ScriptAssemblies/<Assembly>.dll` timestamps; use a reflection probe of the loaded type
when necessary. `Library/Bee/tundra.log.json` carries compiler errors even when the console is empty.
One failing assembly can leave other assemblies running their last good code.

Check discovery as well as failures. An expected new fixture must actually appear; a reduced total
can mean an existing test file was overwritten, so inspect `git status` and the diff first. A zero
total can also mean an empty corpus, an unmatched generated case, or the known post-run initialization
failure. It is not proof that tests passed or that compilation failed.

Do not edit `.cs` during a live test run. The resulting reload can kill PlayMode results or restart
an EditMode run from zero. Markdown work can continue. `Docs/TESTING-LOCKS.md` documents behavior
contracts pinned by tests; those locks do not reserve the live Editor or authorize concurrent runs.

## Bot corpus runs

Read `Assets/Code/Services/Game/Tests/README.md` and `Docs/Bots/README.md` first. `BotCorpus.Root`
uses `BH_BOT_CORPUS` when set, otherwise `<project>/TestLevels/BotCorpus`. The local corpus is ignored
data, not a reproducible fixture download: preserve a fresh backup before rewriting it. Load and
re-save it through the current game after a format change, including the released-format migration
rules; do not assume an old importer can regenerate it. A read/write/read round trip cannot detect
an old default or two readers sharing the same wrong span formula. Compare stored data with the
current rules and retain a census of which rule each object matches.

Long PlayMode corpus runs belong in a ParrelSync clone. Verify its actual project root and corpus
location instead of retaining an instance id. A clone may lack `TestLevels`; configure a clone-local
corpus or junction, then rebuild discovery through an authorized domain reload. An empty-corpus
sentinel passing immediately is not a corpus result. A clone also blocks asset saving by default,
including the test runner's bootstrap scene: changing that preference and restarting the clone are
Editor mutations subject to rule 7.

Narrow a corpus by its input levels and `BotCorpus.Seeds`, not by a generated case name such as
`maze@1234/Reflex`: observed MCP filters matched the fixture/method but not those generated names.
Prefer a clone-local corpus selection; preserve the main data and restore any temporary source
selection after the run. On Windows, inspect a junction's target before removing only the link with
`Directory.Delete(path)`; recursive removal can walk into the source corpus.

ParrelSync instances can share `persistentDataPath`, staged `levels/__bot_*` folders and
`TestResults.xml`. Do not run corpus cases in both instances or let another run overwrite the shared
results. Start through the MCP/CLI route that writes results; a Test Runner window run was observed
to leave no XML. Before a PlayMode run that may save player data, take a fresh backup immediately
before that run and restore that copy afterwards. An earlier session backup may predate the author's
new work.

For corpus progress, inspect the staged `__bot_*` folder and lightweight Editor state. Read the final
`<persistentDataPath>/TestResults.xml` from disk and print only comparison fields. Repeated detailed
`get_test_job` calls can duplicate every large failure report. A single small discovery check after
starting can establish that cases were found; retain results immediately before another run replaces
them. Require both a file newer than the run start and content identifying the intended run. Neither
mtime nor a plausible old total alone establishes freshness.

Validation parity has two guards: stored baselines and the direct generated/reflective-walk comparison
in `Core.Tests/ValidationParityTests.cs`. On a mismatch, compare `.txt.actual`, the corpus change and
the baseline provenance before blaming the code. Do not regenerate merely to turn a failure green.
After an intentional corpus rewrite, review the expected report change with the author before
replacing affected baselines; the fixture writes missing baselines and reports inconclusive on its
first run, and the next run checks them. Keep the direct two-walk comparison in that verification.

## Lost jobs, initialization failures and polling

`Unknown job_id` or a disconnected tracker does not establish that the Editor stopped running. Do
not start a second run while Editor state still owns a current job. Wait for a fresh, ready state
with no current job, or obtain that run's results from disk. Clear only a confirmed orphaned tracker
record; `clear_stuck` cannot cancel a case that Unity still owns. Stopping Play mode externally can
leave a corpus case busy until its own timeout; the Test Runner's Stop is a separate UI action.

On 2026-09-12, the first PlayMode request after a completed run sometimes discovered zero cases and
overwrote the previous XML. On 2026-10-12 an unfocused EditMode request sometimes failed to initialize
with a null total. Retry once only after confirming no run is active; then inspect routing, discovery
and Bee compilation evidence if it still finds nothing.

Polling policy depends on the run. A 2026-09-17 unfocused EditMode run advanced with successive MCP
polls rather than elapsed sleeps; when that exact symptom recurs, lightweight status polls or focusing
the Editor can help. Focus-throttled ticking was a hypothesis, not a proven cause. This observation
does not replace the corpus disk-results procedure above. Coroutine EditMode fixtures also timed out
while unfocused on 2026-09-10; do not silently reduce the chosen testing mode to conceal that failure.

For per-test timing, request details only when needed and parse a large returned artifact on disk.
Some failed-run responses omit `result`; split by assembly/category/fixture or use the XML rather
than treating a missing details object as a successful run. Recovery details are in
`Docs/TROUBLESHOOTING.md`.

## Async EditMode tests

EditMode runs on the main thread, the only one Unity posts continuations to, so blocking on a task
deadlocks the Editor: async cases are `[UnityTest]` + `ToCoroutine`, and `AsyncDisciplineTests` bans
the blocking forms in the test sources.

Why particular fixtures are shaped as they are - harness limits, what each lock pins - is
`Docs/TESTING-LOCKS.md`.

## What the suite does not answer

Whether it *looks* right, *feels* right, or holds up in Play mode. That stays with the author, which
is why a task ends with concrete manual steps - which screen, which click, what output confirms it.
