# Status lines and refutation scopes for `Docs/Issues/`

## Goal

Every file in `Docs/Issues/` opens with a status line saying what it currently *is*, and every
refutation inside those files carries the scope its measurement was taken under - the two conventions
`Docs/Issues/README.md` now states and that 41 existing files predate.

## Context

`Docs/Issues/README.md` was written as part of `DOCS_PROCESS_PLAN`. It describes a format the folder
does not yet follow: the files were written one at a time over the project's life, and each opens
however its author felt like that day.

The two things being fixed are not cosmetic:

- **A reader cannot tell a built subsystem from a rejected design by looking.** Several files here
  describe something in the present tense that was never merged, and at least one describes something
  that shipped and was then reverted. Getting that wrong sends a session implementing against a
  design that lost.
- **A refutation without its conditions is folklore.** "Ruled out" is always scoped - a technique
  that lost on a mid-range Android phone has not been refuted for desktop, and a number from one
  level says nothing about a level ten times the size. Folklore is harder to overturn than an open
  question, because it looks settled.

41 files, of which 8 already contain a "ruled out" passage in some form
(`AUDIO_DECODER`, `AVATAR_HUD`, `BUILTIN_LEVELS`, `EFFECTS`, `FRAME_ORIGIN`, `LOADING`,
`LOADING_VOLCANO_HANDOFF`, and whichever others use different wording - the grep is
`ruled out\|refuted\|does not help\|not worth it`).

This is a **reading** job, not a scripted one. The status of a document is not derivable from its
filename, its mtime or its git history: the question is whether the thing it describes is in the tree
today, and answering it means reading the file and then checking the code.

## Files

Modified: every `.md` under `Docs/Issues/` except `README.md` - 41 files.

Created: nothing.

## Steps

**1. Build the inventory.** List the 41 files with their size and last commit date. For each, record
in a scratch table: which subsystem it is about, and which source paths would prove whether it
shipped.

Verify: the table has 41 rows and no blank cells.

**2. Classify each file, in batches of about eight.** For one file: read it, then check the tree for
the thing it describes. Produce one of these, with an absolute date:

```
> **Status:** built and shipped, YYYY-MM-DD. Kept for the rejected alternatives.
> **Status:** rejected by measurement, YYYY-MM-DD. Superseded by nothing.
> **Status:** designed, not built. No code exists.
> **Status:** built, then reverted whole on YYYY-MM-DD. Nothing of it is in the tree.
> **Status:** reference, kept current. Not a record of one investigation.
```

The date is the one the *work* happened, taken from the file's own content or from
`git log --diff-filter=A` on the paths it names - **not** the date this plan is executed.

**Do not invent a status you cannot defend from the tree.** If a file cannot be classified in a few
minutes of reading, write `> **Status:** unclassified - see the note at the end of this file.` and
add a short note saying precisely what is unclear. An honest unknown is worth more than a confident
wrong answer, and it names the next question.

Verify per batch: `head -3` on each file shows the status line directly under the title, separated by
one blank line, and nothing else moved.

**3. Scope the existing refutations.** In each file that already rules something out, put the
measurement's conditions on the line under it:

```
  Scope: measured on HARDWARE / DATA-SET / BUILD-CONFIGURATION.
```

Where the file does not record those conditions - and several will not - write
`Scope: not recorded; treat as unscoped and re-measure before relying on it.` **Do not reconstruct a
scope from memory.** A guessed scope is exactly the folklore this is meant to remove.

Verify: `grep -c "Scope:" Docs/Issues/*.md` is non-zero for every file that contains a refutation.

**4. Fix the two wrong-direction files, if reading finds any.** A file here that is really work to be
done belongs in `Docs/Plans/`, and a file there that is really a measurement belongs here. Move it
with `git mv` and report the move; do not rewrite its contents in the same pass.

## Verification

```sh
ls Docs/Issues/*.md | wc -l                      # 42, including README.md
head -3 Docs/Issues/*.md | grep -c "Status:"     # 41
grep -L "Status:" Docs/Issues/*.md               # only README.md
```

No test run. Nothing outside `Docs/` is touched.

## Out of scope

- **Rewriting the bodies.** Status lines and scope lines only. A history that reads badly stays as it
  is; improving it is its own task and a much larger one.
- **Deleting anything.** A file that turns out to describe a dead end still records the dead end.
- **The `Docs/Architecture/` files.** They are descriptions of what is, not records of what was
  tried, and they carry no status line.
- **Committing.** Rule 2.

---

## Outcome, written at execution

Executed 2026-09-16. Steps 1, 2 and 4 ran as written; **step 3 did not, and the author changed it
mid-execution.**

- **Step 2 landed in full.** 41 status lines, one per file, each `+2/-0`. Four files carry a BOM and
  two use CRLF (one has both); every one was preserved. The breakdown: 25 built and shipped, 4 built
  with a named remainder, 3 never built, 3 decisions rather than changes, 2 references, 1 closed
  audit, 1 investigation whose premise has since moved, and `VERSIONS_HISTORY.md`, which is **written
  in Russian and violates rule 3** - flagged in its status line as known debt, like
  `TESTING_COVERAGE_PLAN.md`.

- **Step 3 was written against refutations this folder does not have.** It assumed a scope line under
  every bullet. In practice the ten "rejected"/"ruled out" sections split two ways: half state the
  measurement's conditions ONCE at the top of the document (`EFFECTS_HISTORY` names the device in its
  third paragraph, `SHADER_HISTORY` has a "The device and the scene" section, `MODEL_CODEGEN_HISTORY`
  states the corpus and the pass count), and half reject alternatives on STRUCTURAL grounds - no
  stencil in the content path, no per-vertex colour in the format, a WinZip extension is not a
  standard - where no measurement was ever taken and a scope line would claim one that does not
  exist.

  What was done instead, on the author's call: **six sections got one `**Scope:**` line under their
  heading** (`EFFECTS_HISTORY` §5, `LOADING_VOLCANO_HANDOFF` §4, `SHADER_HISTORY`'s closed list,
  `MODEL_CODEGEN_HISTORY` §3, `AUDIO_DECODER_HISTORY`'s comparison table - flagged as estimates, not
  measurements - and `LOADING_HISTORY`, which got **`Scope: not recorded`** because nothing in that
  file names a machine or a build configuration). Sections rejecting on design grounds were left
  alone. `Docs/Issues/README.md` was amended to say all of that, so the convention now matches what
  the files can honestly carry.

- **Step 4 found nothing to move.** The one hybrid is `GUIDE_HISTORY.md` - waves 1-7 done, 8 and
  after not started. Splitting it to satisfy a folder boundary would cost more than it buys; its
  status line says where the line falls.

- **One correction to `Docs/Issues/README.md` beyond the above:** it said the status line goes
  *before* the title, and this plan said *under* it. Under the title won - a Markdown document starts
  with its heading - and the README now says so.
