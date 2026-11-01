# Plans

**This is how a feature gets built here.** A capable model writes the plan; a cheaper, faster model
executes it. The plan is the handoff document between the two, and it is written for someone who was
not in the conversation that produced it.

A plan is not required for ordinary bug fixing - a mid-tier model reads the code, finds the cause and
fixes it. Reach for a plan when the work spans several files, changes an interface, adds a system, or
has an order that matters.

## Status lives in the filename

| Filename | Means |
|---|---|
| `NAME_PLAN.md` | **active** - being executed, or waiting to be |
| `NAME_PLAN_COMPLETED.md` | executed and verified |
| `NAME_PLAN_FAILED.md` | attempted, did not work, reason recorded inside |
| `NAME_PLAN_CANCELLED.md` | dropped before or during execution |

No suffix means active. That is the only state you have to remember; everything else is a suffix
added when the plan stops being work-in-progress.

**Completed plans stay.** A finished plan is the record of *why* a feature is shaped the way it is -
which is the question a diff cannot answer. Deleting it costs that.

Names are `UPPER_SNAKE_CASE`, matching `Docs/Issues/`. A file whose subject is a specification rather
than a sequence keeps the `_SPEC` suffix it already has and takes the status suffix after it -
`HYBRID_BOT_SPEC_CANCELLED.md`.

## The border with `Docs/Issues/`

Both folders hold work that is not finished, and the difference is which direction the file faces.

- **`Docs/Plans/` faces forwards.** It is work to be done, in an order, by someone who was not
  present when it was decided. It is consumed and then closed by a suffix.
- **`Docs/Issues/` faces backwards.** It is what was tried, measured and mostly refuted, plus the
  analyses that answered "could we" without writing code. It is never closed; it is read before
  diagnosing something in that area. Its own conventions are `Docs/Issues/README.md`.

A plan that has landed does not move to `Issues/`. It gets `_COMPLETED` and stays. If the work
produced measurements worth protecting from being re-run, those go into an `Issues/*_HISTORY.md`,
and the plan links to it.

**Two things that face forwards and are still not plans:**

- **`Docs/TODO-TRIAGE.md` is the queue, not a plan.** It sorts every `// TODO` in the tree by how a
  session should approach it (auto / plan mode / after 1.0.0). An entry there becomes a plan here only
  when someone takes it and it needs steps; the queue keeps its own bucket either way.
- **A history may carry live work without being split.** `SHADER_HISTORY.md` ends in a ranked list of
  optimisations nobody has started, and `GUIDE_HISTORY.md` in the guide waves that were never
  written. The list stays where it is while it only means something beside the measurements above it;
  it moves here when someone is about to execute it, and the history keeps a line pointing at the
  plan. Either way the file's status line says the work is there.

## What a plan contains

Written on the assumption that the executor has the repository and nothing else:

- **Goal** - one sentence on what will be true afterwards.
- **Context** - why this is being built, what it replaces, what it must not break.
- **Files** - exact paths, created or modified.
- **Steps** - small, ordered, each independently checkable. A step that cannot be verified is a step
  that will be reported done without being done.
- **Verification** - the commands and the expected output. Not "make sure it works". Which test mode
  a step calls for is `Docs/TESTING.md`.
- **Out of scope** - what a reasonable reader might assume is included and is not.

No placeholders, no "TBD", no "handle edge cases". A step the executing model has to interpret is a
step the planning model did not finish.

## Executing one

The `.agents/skills/execute-plan/SKILL.md` skill is the procedure. Work top to bottom. When the plan turns out to be wrong -
and it sometimes is, because it was written without running the code - **stop and say so rather than
improvising around it.** The cheaper model guessing at intent is exactly the failure this split is
meant to prevent.

Mark the status in the filename when execution ends, whichever way it ended. A plan left active after
the work is done is one the next session will try to execute again.

**Rule 2 still holds inside a plan.** A step never says "commit"; the author commits. **Rule 11 holds
too** - since 1.0.0 a plan that changes the on-disk format bumps the generation and writes the
snapshot and migrator (`Docs/VERSION-BUMP.md`, "After release"), and a step that changes it in place
is a step the plan got wrong.
