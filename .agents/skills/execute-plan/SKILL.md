---
name: execute-plan
description: Use when the author points at a plan in Docs/Plans/, when carrying out previously planned work, or when closing or recording the outcome of an executed plan.
---

# Executing a plan

A plan in `Docs/Plans/` was written by a model that had a conversation you did not have. It is the
handoff between planning and execution, and **it is the specification, not a suggestion.** The
conventions it was written under are `Docs/Plans/README.md`; read that once if you have not.

## Before the first step

1. **Read the whole plan.** All of it, including *Out of scope* - the most common way to ruin a plan
   is to do the thing it explicitly excluded.
2. **Read what it points at.** The plan names files and documents; the ones it names are the ones it
   assumes you have read.
3. **Check the filename.** A `_COMPLETED`, `_FAILED` or `_CANCELLED` suffix means this plan is not
   work to do. Stop and ask.
4. **Check that the world still matches.** A plan written weeks ago may name a file that moved. Spot
   check two or three of the paths in *Files* before starting, not after.

## Working through it

Top to bottom, in the plan's order. The order is load-bearing unless the plan says it is not.

**Run each step's own verification before moving to the next.** That is what the verification lines
are for, and a step whose check you skipped is a step you will report as done without knowing. If a
step's verification is a test run, `Docs/TESTING.md` says which mode it means.

Keep the plan open as you go. A plan of a dozen steps is also a checklist - track it as one.

## Delegation, when authorized

A plan or the author may authorize independent work through available subagents. Give each one a
bounded task: owned paths, required inputs, exact output, verification and permission limits. Keep
ordered dependencies with the coordinator, require progress and a final report back to it, and review
the integrated result. A role or delegation does not grant Unity mutation or assembly creation
permission. When delegation is unavailable or not authorized, execute the same plan directly.

Installed workflow plugins are optional aids. This procedure requires no Superpowers plugin,
retired client hook or client-specific task tool.

## When the plan is wrong

It happens, because it was written without running the code. **Stop and say so. Do not improvise
around it.** The executor guessing at intent is the exact failure this split is meant to prevent, and
a plan quietly "fixed" mid-execution produces work nobody designed and nobody reviewed.

Report: which step, what the plan assumed, what is actually there, and what the options look like.
Then wait. A small factual correction - a path that moved, a renamed method - you may absorb and
mention; anything that changes what gets built is the author's call.

If the work is abandoned partway, say what landed and what did not **in the plan file**, then give
it `_FAILED` or `_CANCELLED`. A half-executed plan with no record is worse than no plan.

## Closing it out

**Rename the file to its outcome** - that is the only thing that marks a plan as no longer work:

| Outcome | Rename to |
|---|---|
| executed and verified | `NAME_PLAN_COMPLETED.md` |
| attempted, did not work | `NAME_PLAN_FAILED.md` - reason inside |
| dropped before or during | `NAME_PLAN_CANCELLED.md` - reason inside |

Use `git mv` for ordinary tracked Markdown. For an instruction or plan asset under Unity's asset
roots, preserve its existing `.meta` and follow the authorized Unity move workflow; never hand-write
metadata or invent a GUID. **Completed plans stay in the folder** - a finished plan is the record of why a feature
is shaped the way it is, which is the question a diff cannot answer.

If the work produced measurements worth protecting from being re-run, those belong in an
`Docs/Issues/*_HISTORY.md` with their scope line, not in the plan. `Docs/Issues/README.md` is the
format.

## Two rules that hold inside every plan

- **Rule 2 - never commit.** A step that says "commit" is a step to ignore; the author commits. Offer
  a message if asked.
- **Rule 11 - since 1.0.0 every existing model change is a bump with a migrator.** A step that changes the
  on-disk format IN PLACE - no generation bump, no snapshot, no migrator, or a compatibility shim
  standing in for one - is a step the plan got wrong: stop and say so. `Docs/VERSION-BUMP.md`, "After
  release", is the procedure a correct step follows. Read `Docs/AgentRules/sdk-format.md`: take
  `ModelGenerations.Current + 1` from the global counter, freeze the old snapshot and add the
  migrator; refuse newer files with `NewerGenerationException`. A wholly new independent model that
  touches no existing domain is not a bump. Preserve the generated model contract, including frozen
  snapshots; rebuild Roslyn after any source change there.

## Finish the way every task here finishes

Report the actual numbers from any test run, and end with concrete manual steps for the author -
which screen to open, what to click, what output confirms the work landed.
