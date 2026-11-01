---
name: folder-instructions
description: Use when a folder holds non-obvious knowledge or needs a navigation index, when deciding whether it needs AGENTS.md, or when a folder instruction file needs registration or has grown into a Docs/ document.
---

# Starting a folder's `AGENTS.md`

## The threshold

A folder gets an `AGENTS.md` with content when **either** holds:

1. **It contains knowledge you could not get by reading its code.** A constraint imposed from
   outside, a contract with another folder that must stay in lockstep, an ordering that looks
   arbitrary, a rejected alternative, a trap someone already fell into.
2. **It is an index.** Several layer files here exist mostly to say what each subfolder owns and
   which one answers a given question - the root `AGENTS.md` marks those "**per-subfolder**, that
   file is the index". That is a legitimate whole purpose for a file.

**What disqualifies content:** anything a reader would learn by opening the folder. A list of the
files in it, a restatement of what the classes are named, a summary of what the code does. That is
not neutral filler - it is negative value, because it goes stale while reading as authoritative.

## The header

Every file below the root opens with the path it documents and a pointer to its nearest ancestor
that has content:

```markdown
# AGENTS.md - `Assets/Code/Services/GameEditor/Timelines`

Read `Assets/Code/Services/GameEditor/AGENTS.md` first - it carries the screen map and the
editor-wide conventions. This file is folder-local.
```

The path in the title is the real path, backticked. The parent named is the nearest ancestor with
content, which may be the root `AGENTS.md`.

## Sections

Use the ones that have something in them. An empty section is worse than a missing one.

| Section | Holds |
|---|---|
| **Folder index** | one line per subfolder - what it owns, not what is in it |
| **Mental model** | the shape you have to hold in your head to read this code at all |
| **Invariants** | what must stay true, and what breaks silently when it does not |
| **Conventions** | what is done consistently here, where it differs from the layer |
| **Traps** | what has already gone wrong here, and what the symptom looked like |
| **Files that punch above their size** | the small file everything else depends on |

**Traps is usually the most valuable section and the one most often left out.** If you are writing a
file straight after debugging something, that is the section to write first.

## Register it

A file nobody finds does nothing. When the new file is one a session would need pointing at:

- add a row to **The map** in the root `AGENTS.md` - the Subsystems table for a question, the Layers
  table for a place to work in;
- add the line to the parent folder's own index, if it has one.

## Size, and when it stops being a folder file

Create or expand files only for the folder knowledge the current task actually exposed. This is not
a mandate to add instruction files to every folder, split existing indexes or restructure the tree.
Keep inherited rules in the nearest ancestor and read them before applying folder-local guidance.

Keep it under roughly 60 lines. This is guidance, not a hard cap that forces a split. Past that it is
usually holding a document rather than folder-local knowledge, and the repository already has homes
for those:

| What it turned into | Where it goes |
|---|---|
| something tried, measured and mostly refuted | `Docs/Issues/*_HISTORY.md` - conventions in `Docs/Issues/README.md` |
| a feasibility answer with no code written | `Docs/Issues/*_ANALYSIS.md` |
| work to be done, in an order | `Docs/Plans/` - conventions in `Docs/Plans/README.md` |
| a subsystem's full description | `Docs/Architecture/` |

The folder file then keeps one line pointing there. Moving knowledge out is not deletion, and the
pointer is what stops the next session re-deriving it.

## Check before you finish

- Is a new file justified by non-obvious knowledge or a useful index, without duplicating inherited rules?
- Does every sentence survive *"could the reader have got this from the code?"*
- Does the header name a parent that actually exists and actually has content?
- Is anything here also stated somewhere else? Two copies of a fact will disagree eventually - keep
  the one closer to what it describes and link from the other.
- Is it **English**? Rule 3 - every word in this repository is, including this file.
