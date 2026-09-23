---
name: changelog
description: Write or close an entry in this project's changelogs - CHANGELOG.md in the repo root for the client and Assets/Plugins/BulletHeroSDK/CHANGELOG.md for the SDK. Use when a change is worth recording, when a version is being bumped or tagged, when asked what changed in a release, or when an entry has to be reconstructed from the code. The files are data only, so every rule about scope, headings, length and voice lives here.
---

# Writing a changelog entry

Two files, and a third one later. **They carry entries and nothing else** - no preamble, no
explanation of the format, no note about how they are maintained. That is what this skill is for, and
a file that starts explaining itself has been written wrong.

## Each file covers its OWN project, and nothing else

| File | Covers | Read by |
|---|---|---|
| `CHANGELOG.md` (repo root) | the client: the game and its editor | the author, and whoever wants to know what shipped |
| `Assets/Plugins/BulletHeroSDK/CHANGELOG.md` | `BH.SDK` - the library's public API | modders, external tools, the future server |
| the server's own, when it exists | the back alone, same rules | - |

**Nothing is copied between them.** An SDK change is written in the SDK's file and never repeated in
the root one, even when the same release ships both. They are separate projects with separate
versions and separate readers, and a line duplicated in two places is a line that will disagree with
itself the first time one copy is edited. The front does not take part in any of this.

A client entry may still MENTION the SDK when the client's own behaviour depends on the change, as an
aside inside its line - but it never carries the SDK's entry.

**Why one file per repo rather than a folder of fragments.** A fragment per change (towncrier,
changesets) exists to stop contributors colliding in one file. There is one author here, so there are
no collisions to stop, and git already gives the per-version diff that a file-per-version would
duplicate.

## What gets a line, and how many

**At most 10 lines in one release, and fewer is the normal case.** The list is what the release WAS,
not what the diff contained. If there are more than 10 candidates, the extra ones were never worth a
line - do not split the section, do not add a "minor" bucket at the bottom.

**A small change gets nothing.** A reader of this file is deciding whether to care about the release,
and a line that cannot change that decision is noise. So no line for:

- a rename, a moved file, a formatting or comment pass
- a refactor with no behaviour on the other side of it
- a test added for code that did not change
- documentation, `CLAUDE.md` edits, plans
- an internal element or helper nothing outside its own screen can see
- a fix for a bug introduced earlier in the same unreleased section - delete the original line instead

The three that always earn one: behaviour an author or a player will notice, a number that was
re-measured, and a break in something that used to work differently.

## Where an entry is written, and when

**Into `## [Unreleased]`, while the work is happening** - not reconstructed at release time. The
commit messages in this repo are "audio fixes and overall fixes", so an entry written out of the log
later is a guess dressed up as a record.

Closing that section into a version is a step in `Docs/VERSION-BUMP.md`, sitting next to the bump
itself for the same reason `bundleVersionCode` does.

## Shape

### The root file

```markdown
## [Unreleased]

## gv 0.11.2 - 2026-09-18

sv 0.11.2 · mg 1

- ...
```

- The heading is a `gv`, with `sv` and `mg` on the line under it. The three axes move apart, so
  "v0.11.2" alone says nothing about which one moved
- `sv` goes on that line whether it moved or not - that line is the only thing here that answers
  which SDK the release shipped against, since the entries themselves never cross over
- A flat list of lines, no sections

### The SDK file

```markdown
## sv 0.11.2 - 2026-09-18

### Added

- ...
```

- `Added` / `Changed` / `Removed` / `Fixed`, only the ones with something in them
- A JSON key is written out in full (`expansion_mask`), because that is the part that reaches a file
  on someone's disk
- **`mg` never appears here.** Since 1.0.0 a model change is a bump with a migrator, so an older file
  still opens and the generation number is nothing a player acts on - `.claude/rules/sdk-format.md`.
  What IS written is what the player notices: "files from this version do not open in older ones"

## How a line is written

**One or two sentences. A third means the line is carrying a design record it should not be** - that
belongs in `Docs/Issues/` or in the folder's own `CLAUDE.md`, and the line may point at it.

The author's voice, in English like everything else in the repo - the `kostya-churakov-style` skill
is the full statement and it applies here. What it means for a changelog line:

- No em dash. A spaced hyphen ` - ` in every position where a dash is required
- No period ending a bullet
- **An evaluation carries its reason, and a number beats an adjective.** "faster audio loading" is
  not a line; "4 ms against 385 ms on a device" is
- Say what a thing IS, not that it was improved. A reader wants the new rule, not the verb
- A refuted or reverted value keeps its old number in the line, since that is what makes the change
  legible: `SamplingMarginRadii is 1, down from 12`
- First person is allowed and normal. Marketing, praise and summarising flourishes are not

## History

There is nothing before `gv 0.11.2` / `sv 0.11.2` in either file, deliberately. The `gv` tags stop at
`gv0.9.0` and the commit messages cannot carry the rest, so the earlier releases were left out rather
than invented. Do not backfill them.

## Size

With a cap of 10 lines per release the root file grows slowly, but when it passes about a thousand
lines the closed minors move to `Docs/Changelog/CHANGELOG-0.11.md` and the root keeps the current one.
Split by TIME, never by version - a file per release is the arrangement this format exists to avoid.
