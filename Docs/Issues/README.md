# Issues

Investigations, not tickets. This folder exists so that **a refutation has somewhere to live.**

The strongest reason this project has for refusing something is "not worth it, by measurement" - and
that only works while the measurement is written down somewhere durable. Otherwise the same idea is
proposed, tried and abandoned once a year, and each round costs what the first one did.

`Docs/Plans/` holds work that faces **forwards**; this folder holds what was **tried**. A plan does
not move here when it lands - it takes a `_COMPLETED` suffix and stays where it is. What moves here
is the measurement it produced.

## Three kinds of file

| Suffix | Means | Written when |
|---|---|---|
| `*_HISTORY.md` | tried, measured, and mostly refuted | after the work, whatever the outcome |
| `*_ANALYSIS.md` | feasibility; no code was written | after reading enough to answer "could we" |
| one-offs | a reference document with no other home | rarely, and named for its subject |

Names are `UPPER_SNAKE_CASE`, matching the rest of `Docs/`. **`_PLAN` and `_SPEC` are not suffixes
here any more** - those face forwards and belong in `Docs/Plans/`.

The one-offs are `IL2CPP_CHECKS.md` and `LOADING_VOLCANO_HANDOFF.md`. They are not a fourth
category to grow - a new document is a history or an analysis unless there is a reason it is neither.

## Every file opens with a status line

Directly under the title, separated by one blank line, a blockquote states what this file currently
*is* - because the single most expensive mistake a reader makes here is treating a design that was
never built as a record of something that happened.

It goes under the title rather than above it because a Markdown document starts with its heading;
a blockquote above `#` reads as a stray fragment in every renderer.

```
> **Status:** rejected by measurement, 2026-03-14. Superseded by nothing.
> **Status:** built and shipped, 2026-05-02. Kept for the rejected alternatives.
> **Status:** designed, not built. No code exists.
```

Dates are absolute. "Recently" and "currently" rot, and a document here outlives the release that
produced it.

## Every `*_HISTORY.md` carries the refutations section

```
## Hypotheses ruled out by measurement - do not re-test these

- HYPOTHESIS. Measured WHAT, got NUMBER, against THE-ALTERNATIVE-IT-LOST-TO.
  Scope: measured on HARDWARE / DATA-SET / BUILD-CONFIGURATION.
```

**The scope is not optional, and it belongs wherever it is true.** "Refuted" is always scoped to the
conditions that produced the measurement: a technique that lost on a mid-range Android phone has not
been refuted for a desktop build, and a result from one level says nothing about a level ten times
the size. Without the scope the section stops being evidence and becomes folklore - and folklore is
harder to overturn than an open question, because it looks like it was already settled.

Three placements, in order of preference - **repeating one scope under every bullet is noise, not
rigour**:

| Where | When |
|---|---|
| one `**Scope:**` line under the section heading | every bullet shares the same conditions, which is the usual case |
| a `Scope:` line under one bullet | that bullet's conditions differ from the section's |
| `**Scope: not recorded.**` | the conditions were never written down - say so plainly and do not reconstruct them |

**This applies to refutations by MEASUREMENT.** A section rejecting alternatives on structural or
design grounds - there is no stencil in the content path, the format has no per-vertex colour, one
scheme covering two cases beats drag-and-drop convenience - carries its reason in the sentence
itself and takes no scope line. Writing one there claims a measurement that never happened.

Re-testing something listed here is allowed when the scope has changed. Say which part of the scope
moved, in the file, when you do.

Read the matching history before diagnosing that subsystem. A refutation is scoped to the recorded
failure as well as the device: changing particle capacity did not cure an old driver kill, which
does not rule it out for a later saturated GPU. Read the code/configuration comment implementing a
decision before using a changelog symptom as its cause. Android's Vulkan-only black-screen incident
is recorded with that distinction in `ANDROID_GRAPHICS_API_HISTORY.md`.

Before replacing a documentation section with a pointer, inventory its distinctive identifiers,
paths and measured values, then verify each survives in the destination or another authoritative
document. A pointer is equivalent only when the target already contains the facts. Keep the
standing facts and measured negatives in their proper topic; do not recreate a session chronology.

## What a history is not

- **Not a chronology.** Keep the measured numbers and the refuted hypotheses; drop the sequence of
  who tried what on which day. The question a reader arrives with is "what is true", not "what
  happened".
- **Not a duplicate of the code.** If the current behaviour is readable from the source, the history
  covers only why the alternatives lost.
- **Not a place for repair instructions.** Work to be done is a plan.
