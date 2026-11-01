# Working with project agents

This workflow applies to any agent working on Bullet Hero. Folder instructions, rule documents,
and project knowledge are the authority; client-specific settings only connect those instructions
to the available tools. The author keeps the existing project permissions and commit ownership.

## Read the context for the files you will touch

1. Read the repository root `AGENTS.md`. Before editing a file, find the maintained `AGENTS.md`
   files governing its folder, read the nearest one, and follow its explicit parent pointers.
   A session launched at the root must do this for deep files too. Do not assume that opening a
   source file automatically loaded all the instructions below the launch directory.
2. Follow the root rule map into `Docs/AgentRules/` for the file types and operations involved.
   Preserve the seven existing rule scopes; a code-comment edit and a Unity asset move can need
   different rules. Read the relevant architecture and issue-history entries before re-deriving
   an established decision or repeating a measured investigation.
3. Consult `Docs/AgentMigration/MEMORY_INDEX.md` when prior project lessons may apply. Its links
   lead to authoritative documents; its source labels are provenance, not a second set of rules.
4. If `.agents/local-context.md` exists, use it for this device's paths and applicable private
   references. It cannot override project permissions or factual source documents. Do not copy it
   into shared documentation.

Run a submodule as its own repository when checking standalone behavior. Its local instructions
and procedures must not require a file that exists only in a parent checkout. In a parent task,
also respect the parent project's rules for dependency and submodule changes.

## Coordinator and child tasks

The main agent coordinates the requested outcome. It reads the governing context, determines
dependencies, assigns owned paths, integrates shared changes, verifies evidence, and reports to the
author. Use children for independent investigations, disjoint edits, and independent review.
Keep small dependent steps with the agent that already owns their context.

Every handoff contains:

- The goal and concrete expected result.
- The repository or checkout, owned paths, and paths the child must not edit.
- The applicable instruction and rule paths, relevant facts, and existing interfaces.
- The verification command or observation, evidence to return, and known limitations.

A child reads the instructions itself; do not assume it inherited the coordinator's conversation.
It reports changed files, observed results and counts, unresolved questions, and any scope conflict.
It does not delegate further unless its task explicitly authorizes that. Resume the same child for
focused corrections when possible. An independent reviewer assesses requirements and actual diffs;
an implementer's assertion of success is not independent verification.

## Parallelism and shared resources

Parallel workers may edit disjoint owned files. One agent integrates shared root instructions,
indexes, configuration, and source-accounting files. Resolve overlapping ownership before editing;
do not overwrite another worker's changes or reset unrelated working-tree work.

Only one operator controls a live Unity instance at a time. Confirm project identity and Editor
state before using it. No worker edits C# while a corpus run is active. Follow `Docs/TESTING.md`
for its existing modes, categories, result-reading guidance, and assembly filters. The behavior
contracts in `Docs/TESTING-LOCKS.md` are distinct from exclusive access to the Editor.

Reading state and running tests remain authorized under the project's existing rules. Mutations
retain the author permissions and the three narrowly defined standing exceptions documented in
`Docs/AgentRules/mcp-usage.md`. A role name, a plan-mode label, or an automation hook grants no
additional authority. Do not ask again for a concrete action already covered by the author's
instruction. If a required action is not authorized, identify it and continue independent work.

## Verification and handoff

Use `execute-plan` for a plan in `Docs/Plans/`; preserve the established filename lifecycle. Run
the checks required for the change and report actual discovered, passed, failed, and skipped
counts. An exit code without a discovered test count is insufficient evidence for a test run.
When Unity is unavailable, the headless SDK command covers only the SDK:

```powershell
dotnet test Assets/Plugins/BH.SDK/Tests/BH.SDK.Tests.csproj
```

Report any environment limitation and the exact failed operation. Do not substitute static
validation for a live check or invent visual results. Give concrete manual verification steps
when behavior needs the author's observation. Do not commit, stage unrelated files, publish,
or alter dependency versions unless the author has explicitly requested that operation.

## Maintain the knowledge in place

Use `folder-instructions` when adding or updating local knowledge. Preserve the optimized folder
boundaries. Keep general rules in their existing authoritative homes, link detailed subsystem
knowledge, and retain the conditions and dates attached to incidents or measurements. Reconcile a
new lesson with current code and existing documents before adding it; avoid duplicate facts.

New durable knowledge belongs to the project, not a proprietary client's private database. Never
require raw session histories for a routine task. Historical tool names may remain in factual
records; maintained operational instructions must resolve to the current universal paths.
