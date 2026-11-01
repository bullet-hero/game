---
paths:
  - "**/*.cs"
---

# Code comments: short, current, and never a second copy of the docs

Part of rule 3 in the root `AGENTS.md`. A comment is read by every session that opens the file,
whether or not the session needs it, so a paragraph in code costs context on every read; a
paragraph in `Docs/` costs it only when somebody asks. Explanations therefore live in docs, and the
code keeps only what the reader editing THAT line must not miss.

## What a comment may say

Only what the code cannot say by itself:

- **an invariant or a trap** - "this struct is copied into a job, so nothing derived lives in a plain
  field";
- **a lockstep contract** - name the other side: `// Lockstep: FrameSpanConverter.Write`;
- **a rejected alternative, as one line** - `// Not a prefix max: one level-wide object degrades it
  to a scan.` The measurement behind it goes to a doc, not here;
- **a pointer**, when a doc section must be read before the code is changed:
  `// Why a branching history: Docs/Architecture/OPERATION_GRAPH.md`.

Never: a paraphrase of the code, the history of the code, a measurement, or an explanation that some
doc already holds.

## Placement

Part of the rule, not a style preference:

- **Never split a declaration from its XML doc.** `/// <summary>` sits directly on top of the member,
  with only its attributes between them. A `//` block wedged between the `<summary>` and the
  attributes/signature buries the declaration and breaks the doc-comment-then-declaration shape every
  file here follows.
- **A `//` note goes *above* the XML doc**, separated by exactly one blank line from everything around
  it, so it reads as a standalone note rather than as part of the member below.

## The limits

- **A `//` block is at most 3 lines.** That holds above an XML doc, inside a method, and at the top of
  a file.
- **A `<summary>` is at most 4 lines**, one or two sentences ideally. `<remarks>` is not a way around
  it - the two count together. `<param>`, `<returns>` and the other member tags are not counted;
  keep each to a line.
- **A comment line is at most 110 characters**, indentation included - the width the tree already
  wraps at. A line limit met by widening lines is not met.
- **There are no exceptions** but vendored files (`FastNoise.cs`). Text that does not fit is doc
  material, not a longer comment. `Shared.Tests`' `CommentLimitTests` fails on a block over the line
  limits (it does not measure width).

## No history in code

"Used to", "replaced", "was once", the bug that motivated a line, the approach tried first - all of
it is the git log's job, and what is worth more than the log goes to `Docs/Issues/*_HISTORY.md`.
**A refutation is kept as a fact, not as a story**: write "a capture is never taken - a capture
surviving a stroke retargets the next PointerDown", not "we used to capture the pointer, and one
lost up-event latched the service". The first is true today; the second describes a file that no
longer exists.

## Where an explanation goes

When a comment would outgrow the limits, its content goes to the FIRST place that applies:

1. **It is already said** in `Docs/`, a `AGENTS.md`, a rule, `DocsPublic/` or the SDK's `Docs/` -
   then nothing is written, and the code at most gets a pointer. Check by grepping the identifiers
   and numbers it names, not by reading.
2. **The subsystem already has a doc** (`Docs/Architecture/`, `Docs/Issues/*_HISTORY.md`,
   `Docs/Bots/`, `Docs/Editor/`, the SDK's `Docs/`) - then it is merged into that doc, into the
   section that already covers the subject. A refuted idea with its numbers goes to the
   `*_HISTORY.md`; what the code does now goes to the architecture doc.
3. **Neither exists** - a new `Docs/Architecture/<SUBSYSTEM>.md`, named for the subsystem, never for
   one class, and registered with one line in the owning folder's `AGENTS.md`.

**Never into a per-folder `AGENTS.md` beyond one line.** It is required reading before editing the folder, so
moving a paragraph there saves no context at all. **Never a doc that mirrors one file** - a
`FOO_SERVICE.md` that restates `FooService.cs` is the parallel documentation this rule exists to
prevent, and it drifts from the code exactly as the comment did. SDK code moves its explanations to
the SDK's own `Docs/`, because the SDK is published without this repository.

## Docs point at code, code points at docs - never at a comment

A doc never says "see the header comment of `X.cs`": a comment is not a durable home, and under this
rule it will not be long enough to be one. A doc names the type or member and states the fact itself.

## Tests

The same limits. A test's comment says why the case exists in one line, at most; the scenario it
reproduces is the test's name and body.
