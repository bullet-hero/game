---
name: changelog
description: Write a release's texts - every client block in CHANGELOG.md in the repo root (technical, Steam, Google Play en/ru, itch.io), the SDK's section in Assets/Plugins/BH.SDK/CHANGELOG.md, and the version's page in DocsPublic/<lang>/docs/7_changelog/. Use at stage 2 of a release (after the bump), when asked what changed in a release, or when a release text has to be written for a store. The files are data only, so every rule about blocks, limits, length and voice lives here.
---

# Writing a release's texts

Stage 2 of a release - `Docs/VERSION-BUMP.md`, "A release: five stages". The bump is done, the
author commits next, so everything this skill produces is written in one sitting and then handed over.

**A beta (`X.Y.ZbN`) gets nothing from this skill** - no section, no block, no page, in any file.
The release that follows it is written from `gv<previous release>`, which covers the betas too.

**The files carry entries and nothing else** - no preamble, no explanation of the format, no note
about how they are maintained. That is what this skill is for, and a file that starts explaining
itself has been written wrong.

## Where it comes from: the diff, not the log

**Every text is written from the DIFF since the previous release**, read together with the code it
touches - never from commit messages (they say "audio fixes and overall fixes") and never ahead of
time. There is no `[Unreleased]` section: nothing is written during the work.

```
git diff gv<prev>..HEAD --stat                    # the client, what moved
git diff gv<prev>..HEAD -- <path>                 # then read what matters
git -C Assets/Plugins/BH.SDK diff <old>..<new>    # the SDK: the two submodule pointers
git ls-tree gv<prev> Assets/Plugins/BH.SDK        # <old> is the pointer at the previous tag
```

Uncommitted work belongs to the release too when the author says so - `git diff` against the working
tree then, not against `HEAD`.

## Each project has its OWN file, and nothing crosses over

| File | Covers |
|---|---|
| `CHANGELOG.md` (repo root) | the client: the game and its editor - every block below |
| `Assets/Plugins/BH.SDK/CHANGELOG.md` | `BH.SDK`, the library's public API - modders, tools, the future server |
| `DocsPublic/<lang>/docs/7_changelog/gv-X-Y-Z.md` | the client's release for a player, on the site |
| the server's own, when it exists | the back alone, same rules |

**An SDK change is written in the SDK's file and never repeated in the root one**, even when the same
release ships both. A line duplicated in two places is a line that will disagree with itself the first
time one copy is edited. A client block may still MENTION the SDK when the client's own behaviour
depends on the change, as an aside inside its line.

## What gets a line

**A small change gets nothing.** A reader is deciding whether to care about the release, and a line
that cannot change that decision is noise. So no line for:

- a rename, a moved file, a formatting or comment pass
- a refactor with no behaviour on the other side of it
- a test added for code that did not change
- documentation, `CLAUDE.md` edits, plans
- an internal element or helper nothing outside its own screen can see
- a bug introduced and fixed inside the same release

The three that always earn one: behaviour an author or a player will notice, a number that was
re-measured, and a break in something that used to work differently.

The player blocks choose from what the Technical block chose, never the reverse: a player never gets
a change the technical list left out.

## The root file: one section, five blocks

```markdown
## gv 1.0.1 - 2026-10-05

sv 1.0.1 · mg 1

### Technical

- ...

### Steam

...

### Google Play (en)

...

### Google Play (ru)

...

### itch.io

...
```

- The heading is a `gv`, with `sv` and `mg` on the line under it. `sv` goes on that line whether it
  moved or not - it is the only thing here that answers which SDK the release shipped against
- Newest release on top, directly under `# Changelog`
- **Each block is written separately for its own reader**, not trimmed from another one - they are
  pasted as they are into different places

| Block | Pasted into | Reader | Form | Limit |
|---|---|---|---|---|
| Technical | GitHub Releases, `bullet-hero/releases` | the author, contributors, curious players | a flat list, current rules below | 10 lines |
| Steam | the Steam news post | a player | short paragraphs or a list, plain text - no markdown, Steam uses its own BBCode | about a screen |
| Google Play (en) | "What's new", en-US | a player on a phone | plain text, lines starting with `- ` | **500 characters**, counted |
| Google Play (ru) | "Что нового", ru-RU | the same, in Russian | the same | **500 characters**, counted |
| itch.io | the devlog post | a player who follows the game | markdown | about a screen |

**RuStore takes no text** - it gets the build only, and nothing here is written for it.

**The Google Play limit is hard**: the console refuses 501. Count the characters of each block before
handing it over and say the count. The ru block is written in Russian, not translated line by line.

### The Technical block

- At most 10 lines, and fewer is the normal case. The list is what the release WAS, not what the diff
  contained - more than 10 candidates means the extra ones were never worth a line
- One or two sentences a line. A third means the line is carrying a design record it should not be -
  that belongs in `Docs/Issues/` or in the folder's own `CLAUDE.md`, and the line may point at it
- An evaluation carries its reason, and a number beats an adjective: "faster audio loading" is not a
  line; "4 ms against 385 ms on a device" is
- Say what a thing IS, not that it was improved. A refuted or reverted value keeps its old number:
  `SamplingMarginRadii is 1, down from 12`

### The player blocks

Steam, Google Play, itch.io: what changed for the person holding the game - what they can do now,
what stopped breaking. No type names, no file keys, no internals; a number stays when a player feels
it (a frame time, a load time).

## Voice

Every root block is the author's voice, the `kostya-churakov-style` skill - load it before writing.
What it means here:

- No em dash. A spaced hyphen ` - ` in every position where a dash is required
- No period ending a bullet
- First person is allowed and normal. Marketing, praise and summarising flourishes are not

**The DocsPublic page is NOT in that voice.** It follows DocsPublic's own
`bullet-hero-text-style` (`DocsPublic/.claude/skills/bullet-hero-text-style/SKILL.md` - read it
there): "you" and "the developers", never "I".

## The SDK file

```markdown
## sv 1.0.1 - 2026-10-05

### Added

- ...
```

- `Added` / `Changed` / `Removed` / `Fixed`, only the ones with something in them; the Technical
  block's rules for each line
- A JSON key is written out in full (`expansion_mask`), because that is the part that reaches a file
  on someone's disk
- **`mg` never appears here.** Since 1.0.0 a model change is a bump with a migrator, so an older file
  still opens and the generation number is nothing a player acts on - `.claude/rules/sdk-format.md`.
  What IS written is what the reader notices: "files from this version do not open in older ones"
- **This section is the GitHub Release body word for word** - the SDK's `release.yml` cuts it out by
  its `## sv X.Y.Z` heading when the tag is pushed, and fails the run with nothing published when it
  is missing. So the heading is exactly `## sv X.Y.Z - YYYY-MM-DD`
- Only when `sv` moved. No section, no tag

## The DocsPublic page

`DocsPublic/<lang>/docs/7_changelog/gv-X-Y-Z.md` for EVERY language DocsPublic has (`en`, `ru`, `zh`
today) - the same file name in every language, written at once (DocsPublic's Rule 4), then checked with its `compare-translations`
skill.

```markdown
---
title: Version 1.0.1
date: 2026-10-05
tags: [player]
---

# Version 1.0.1

One line, up to 200 characters: what this version is about.

The body...
```

- `# H1` equals `title`; the first paragraph is the description in listings
- The content of the player blocks, reshaped for a page: `##` sections are allowed when the release
  is large, a flat list when it is not
- UI labels are quoted from `DocsPublic/game/<lang>.yaml`, never from memory (DocsPublic's Rule 5)
- The folder's pages carry no `N_` prefix; `docs/7_changelog/index.md` is its landing page, and the
  sidebar lists the versions by itself - a release is a new file and nothing else
- **The last line is the two commits the release was built from**, as bare 8-character hashes with
  no link: the game's (`git rev-parse --short=8 gvX.Y.Z^{commit}`) and the SDK pointer at that tag
  (`git ls-tree gvX.Y.Z Assets/Plugins/BH.SDK`). One line per language, after a blank line:

  ```markdown
  Commits: game `70bc3b29`, SDK `dfc8d5dc`
  Коммиты: игра `70bc3b29`, SDK `dfc8d5dc`
  提交：游戏 `70bc3b29`，SDK `dfc8d5dc`
  ```

  The tag must exist first, so the line is added at stage 3, after
  the author commits and tags - the release commit cannot carry its own hash. `gv0.0.0` had no SDK,
  and `gv0.5.1`-`gv0.5.4` had neither a submodule pointer nor an `sv` tag, so those pages carry the
  game hash alone (`Commit: game ...`)

## History

- There is nothing before `gv 0.11.2` / `sv 0.11.2` in either file, deliberately. The earlier
  releases were left out rather than invented - do not backfill them
- Releases up to `gv 1.0.0` are a single flat list with no blocks, and stay that way. Do not rewrite
  them into the new shape
- DocsPublic has a page for every `gv` tag since `gv0.0.0`, backfilled from the diffs between tags.
  The ones up to `gv0.3.4` are short history pages rather than change lists, and stay that way

## Size

When the root file passes about a thousand lines, the closed minors move to
`Docs/Changelog/CHANGELOG-<major>.<minor>.md` and the root keeps the current one. Split by TIME,
never by version - a file per release is the arrangement this format exists to avoid.
