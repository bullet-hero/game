# Documentation process — Plans folder, split contexts, three extracted documents

## Goal

Planning and execution become two separate contexts with a durable handoff between them: every plan
lives in `Docs/Plans/` with its status in its filename, the root `CLAUDE.md` says how work gets done,
and three bodies of knowledge that were either inline or nowhere (test run modes, Unity/MCP traps,
`Docs/Issues/` conventions) get their own files.

## Context

Ported from `vertoker_template` (`D:/Projects/Unity/vertoker_template`), the author's Unity project
template, whose `Docs/Plans/README.md` and `Docs/Issues/README.md` are the source for the two
convention documents. The template names files `lowercase_snake_case`; this repository names them
`UPPER_SNAKE_CASE` and keeps doing so — 43 files in `Docs/Issues/` and every reference to them from
`CLAUDE.md`, `.claude/rules/` and the skills would otherwise have to move.

What it must not break:

- **Plans are cited from code.** 22 `.cs` files carry a path to a plan document in a comment, and one
  of them is in the SDK submodule. Moving the files without rewriting those paths leaves 25+ dead
  references behind.
- The root `CLAUDE.md` is a navigator. Every section moved out of it needs a row in the map, or the
  knowledge becomes unreachable rather than merely relocated.
- `Docs/DEPENDENCIES.md` is referenced from exactly one place (`CLAUDE.md:449`); it becomes a rule
  that loads with the manifest instead, so the row changes rather than disappears.

The template itself is not a clean source: its `CLAUDE.md:214` advertises a skill `unity-verify`
whose folder does not exist. Nothing of that skill is ported, because there is nothing to port.

## Files

Created:

- `Docs/Plans/README.md` — done before this plan was written; the plan's own format comes from it
- `Docs/Plans/DOCS_PROCESS_PLAN.md` — this file
- `Docs/Plans/ISSUES_STATUS_LINES_PLAN.md` — the follow-up pass over 43 `Docs/Issues/` files
- `Docs/Issues/README.md`
- `Docs/TESTING.md`
- `Docs/TROUBLESHOOTING.md`
- `.claude/hooks/plan_mode_autoapprove.mjs`
- `.claude/rules/dependencies.md`
- `.claude/skills/new-claude-md/SKILL.md`
- `.claude/skills/execute-plan/SKILL.md`

Moved:

| From | To |
|---|---|
| `Docs/` + `MULTIPLAYER_PLAN.md` | `Docs/Plans/MULTIPLAYER_PLAN.md` |
| `Docs/` + `TESTING_COVERAGE_PLAN.md` | `Docs/Plans/TESTING_COVERAGE_PLAN.md` |
| `Docs/` + `UI_PANEL_COST_PLAN.md` | `Docs/Plans/UI_PANEL_COST_PLAN.md` |
| `Docs/` + `LICENSING-ENFORCEMENT-PLAN.md` | `Docs/Plans/LICENSING_ENFORCEMENT_PLAN.md` |
| `Docs/Issues/` + `VALIDATION_GENERATOR_PLAN.md` | `Docs/Plans/VALIDATION_GENERATOR_PLAN.md` |
| `Docs/Issues/` + `HYBRID_BOT_SPEC.md` | `Docs/Plans/HYBRID_BOT_SPEC_CANCELLED.md` |
| `Docs/Issues/` + `BUILTIN_LEVELS_PLAN.md` | **not recoverable — see step 1** |

The paths in this table are split around the `/` on purpose: this file is rewritten by the same
search-and-replace that step 3 runs over the repository, and a whole old path written here would be
rewritten with it.

Deleted: `Docs/DEPENDENCIES.md` (content moves into `.claude/rules/dependencies.md`).

Modified: `CLAUDE.md`, `.claude/settings.json`, 22 `.cs` files and 8 `.md` files carrying plan paths.

## Steps

**1. Move the plans.** `git mv` each row of the table above. The enforcement plan changes its
hyphens to underscores on the way; the `LICENSING-*` documents that stay in `Docs/` keep theirs.

`BUILTIN_LEVELS_PLAN.md` **cannot be moved and was not.** It exists only as an index entry staged
added-then-deleted, and the blob it points at (`e36e64a`) is not in the object database — `git
cat-file` answers `could not get object info`. Nothing was restored and the author's index was left
exactly as it is. The loss is small: `Docs/Issues/BUILTIN_LEVELS_HISTORY.md` is the design record for
the same subject and the feature shipped (`Assets/Code/Core/Editor/Builtin/`), so the plan had
already done its job. Delete the stale index entry when convenient — it is the author's index, not
this plan's to touch.

Verify: `ls Docs/Plans/` lists eight files including `README.md`; `ls Docs/*_PLAN.md` finds nothing.

**2. Mark the statuses.** Only one of the seven is not active: `HYBRID_BOT_SPEC` was built and
reverted whole on 2026-08-28 by the author's call, which its own first paragraph already records — it
takes `_CANCELLED` in step 1 and needs no edit. The other six stay active, which is spelled by having
no suffix.

`TESTING_COVERAGE_PLAN.md` is **written in Russian and violates rule 3.** Translating 594 lines is
not this plan's work; instead its opening line says so, so the next reader knows it is known debt
rather than an oversight.

Verify: `grep -rl "Status" Docs/Plans/*.md` includes `TESTING_COVERAGE_PLAN.md`.

**3. Rewrite the references.** Point every old path at its new one across `.cs` and `.md` — the four
that were cited (the multiplayer, panel-cost, validation-generator and enforcement plans), each in
both the `Docs/Issues/` and the `Docs/issues/` spelling, since the repository uses both and Windows
does not care. Bare `MULTIPLAYER_PLAN.md` mentions (two, in
`PRE_RELEASE_STRUCTURAL_ANALYSIS.md`) stay bare — they name the file, not a path.
`LICENSING_ENFORCEMENT_PLAN.md` is cited from `CLAUDE.md:490`, `LICENSING-STRATEGY.md:221` and
`VERSIONS_HISTORY.md:318` and changes name as well as folder, so those three take the new spelling.

One of the 22 `.cs` files is `Assets/Plugins/BulletHeroSDK/Tests/Rules/RuleContainerCoverageTests.cs`,
inside the SDK submodule — it is edited like any other file (rule 4), and it lands in that
submodule's own working tree.

Verify: `grep -rn "Docs/MULTIPLAYER_PLAN\|Docs/UI_PANEL_COST_PLAN\|Docs/issues/VALIDATION_GENERATOR_PLAN\|LICENSING-ENFORCEMENT-PLAN" --include=*.cs --include=*.md .` returns nothing.

**A trap, not a formality:** a `.cs` edit in this repository can be silently reverted by the Rider
file watcher. Re-run the grep after editing rather than trusting that the edits stuck.

**4. Install the plan-mode hook.** Copy `plan_mode_autoapprove.mjs` from the template verbatim and add
the `PreToolUse` block to `.claude/settings.json`, merging with the `modelSettings` already there.
The hook is fail-open: any error exits 0 with no output.

Verify: `node .claude/hooks/plan_mode_autoapprove.mjs` with `{"permission_mode":"plan"}` on stdin
prints a JSON object containing `"permissionDecision":"allow"`; with `{"permission_mode":"default"}`
it prints nothing. Both exit 0.

**5. Extract `Docs/TESTING.md`.** Move the whole `## Running tests` section of `CLAUDE.md`
(lines 358–417, four run modes, the two filter kinds, the `vertoker.*` exclusion) into the new file
unchanged. In `CLAUDE.md` leave a four-line stub: the four mode names, that the choice is made by
what the session is doing, and the pointer. Add the row to the map.

Verify: `wc -l CLAUDE.md` drops by roughly 55; `grep -c "Pinpoint" Docs/TESTING.md` is at least 4.

**6. Add the `How work gets done` section** to `CLAUDE.md`, between `## Conventions` and the
shortened `## Running tests`: plan written by a capable model, executed by a cheaper one, the handoff
is the file in `Docs/Plans/`; an ordinary bug needs no plan; a plan that turns out to be wrong stops
rather than improvises. Pointer to `Docs/Plans/README.md`.

Verify: `grep -n "How work gets done" CLAUDE.md` finds one line.

**7. Write `Docs/Issues/README.md`** from the template's, adapted: `UPPER_SNAKE_CASE` names, the four
existing suffixes as this repository actually uses them (`_HISTORY`, `_ANALYSIS`, `_SPEC`, and
`AFTERBEAT_ISSUE.md` as the one-off it is), the status line as the first line of every file, and the
refutations section with its **mandatory scope line**. Note that `_PLAN` is no longer one of the
suffixes here — those live in `Docs/Plans/` now.

Verify: `grep -n "Scope:" Docs/Issues/README.md` finds the template line.

**8. Write `Docs/TROUBLESHOOTING.md`** — symptom on the left, cause on the right, the causes drawn
from `.claude/rules/mcp-usage.md`'s five traps, the root `CLAUDE.md`, and the session memory at
`~/.claude/projects/C--Projects-Unity-Bullet-Hero/memory/`. The entries that belong to the repository
rather than to one session: empty console with `total: 0` means the assembly never compiled and the
errors are in `Library/Bee/tundra.log.json`; a PlayMode run right after a finished one matches zero
tests; `refresh_unity` returns early; a lost `job_id` is not a hung Editor; a `.cs` edit reverted by
the Rider watcher; `--` inside a `.uxml` comment; the repository's mixed CRLF/LF; a write to a
`.asset` behind a live Editor being undone by the next `SaveAssets`.

`.claude/rules/mcp-usage.md` keeps its traps — it loads always and is the shorter surface. The new
file is where the ones with a longer cause go, and it links back.

Verify: `grep -c "^|" Docs/TROUBLESHOOTING.md` is at least 10.

**9. Turn `Docs/DEPENDENCIES.md` into `.claude/rules/dependencies.md`**, with frontmatter
`paths: ["Packages/manifest.json", "Packages/packages-lock.json", ".gitmodules", "**/*.asmdef"]`, so
it loads when a dependency is actually being touched. Delete `Docs/DEPENDENCIES.md` and change the
map row in `CLAUDE.md` to point at the rule.

Verify: `ls Docs/DEPENDENCIES.md` fails; `grep -n "dependencies.md" CLAUDE.md` finds the rules table
row and the map row.

**10. Port the `new-claude-md` skill**, adapted: this repository's per-folder files are indexes as
often as they are documents, several layer files say "per-subfolder, that file is the index", and an
empty one is a reserved slot. Keep the template's threshold test.

**11. Write the `execute-plan` skill** — not in the template, and the gap it closes is that nothing
there says who renames the file. Procedure: read the plan and `Docs/Plans/README.md`, work top to
bottom, run each step's own verification before moving on, stop and report rather than improvise when
the plan is wrong, and rename the file to its outcome at the end. It must also say that rule 2 holds:
the skill never commits.

Verify for both skills: the frontmatter parses, `name` matches the folder, `description` says when to
use it.

**12. Write `Docs/Plans/ISSUES_STATUS_LINES_PLAN.md`** — the follow-up pass that puts a status line on
each of the 43 files in `Docs/Issues/` and a scope line on every refutation they already contain.
That is a reading job across 43 documents and does not belong inside this one.

**13. Close this plan** by renaming it to `DOCS_PROCESS_PLAN_COMPLETED.md`.

## Verification

After all steps, from the repository root:

```sh
ls Docs/Plans/                       # README + 8 plans, this one suffixed _COMPLETED
grep -rn "Docs/MULTIPLAYER_PLAN\|Docs/UI_PANEL_COST_PLAN\|Docs/issues/VALIDATION_GENERATOR_PLAN\|LICENSING-ENFORCEMENT-PLAN" --include=*.cs --include=*.md .
                                     # no output
ls Docs/DEPENDENCIES.md              # No such file
node .claude/hooks/plan_mode_autoapprove.mjs  # with the two stdin payloads above
```

No test run is needed: nothing outside comments changes in any `.cs` file, and no asset is touched.
A compile is still worth having, because a mangled comment is a compile error — the Editor's console
after a `refresh_unity`, or `dotnet build` on `BH.SDK.csproj` for the submodule's one file.

## Out of scope

- **Translating `TESTING_COVERAGE_PLAN.md` into English.** Known debt, recorded in its own status
  line.
- **Putting status lines into the 43 `Docs/Issues/` files.** That is
  `Docs/Plans/ISSUES_STATUS_LINES_PLAN.md`.
- **`Docs/CODE_STYLE.md`, `Docs/ADR.md`, `Docs/AUTHORS.md`.** Three more template documents, declined
  for now: style is enforced by the checked-in `.DotSettings`, decisions are already recorded by
  `Docs/Issues/*_HISTORY.md`, and the author is the only author.
- **The `unity-md-improver` skill.** Declined; the `claude-md-management` plugin already covers the
  audit, and the template's version assumes a three-layer architecture this project does not have.
- **Renaming anything in `Docs/Issues/` or `Docs/Architecture/`.** `UPPER_SNAKE_CASE` stays.
- **Committing.** Rule 2. The author commits.
