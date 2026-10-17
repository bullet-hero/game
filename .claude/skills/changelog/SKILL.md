---
name: changelog
description: Write a release's texts - every client block in CHANGELOG.md in the repo root (technical, Steam and Google Play in every shipped language, itch.io, RuStore), the SDK's section in Assets/Plugins/BH.SDK/CHANGELOG.md, and the version's page in DocsPublic/<lang>/docs/5_changelog/. Use at stage 2 of a release (after the bump), when asked what changed in a release, or when a release text has to be written for a store. The files are data only, so every rule about blocks, limits, length and voice lives here.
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
| `DocsPublic/<lang>/docs/5_changelog/gv-X-Y-Z.md` | the client's release for a player, on the site |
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

## The root file: one section, a block per store and language

```markdown
## gv 1.0.1 - 2026-10-05

sv 1.0.1 · mg 1

### Technical

- ...

### Steam (en)

#### Title

Bullet Hero gv 1.0.1

#### Subtitle

...

#### Summary

...

#### Body

...

### Steam (ru)

(the same four fields)

### Steam (zh)

(the same four fields)

### Steam (zh-Hant)

(the same four fields)

### Steam (ja)

(the same four fields)

### Steam (ko)

(the same four fields)

### Steam (es)

(the same four fields)

### Steam (fr)

(the same four fields)

### Steam (pt)

(the same four fields)

### Steam (de)

(the same four fields)

### Google Play

<en-US>
- ...
</en-US>
<ru-RU>
- ...
</ru-RU>
<zh-CN>
- ...
</zh-CN>
<zh-TW>
- ...
</zh-TW>
<ja-JP>
- ...
</ja-JP>
<ko-KR>
- ...
</ko-KR>
<es-ES>
- ...
</es-ES>
<es-419>
- ...
</es-419>
<fr-FR>
- ...
</fr-FR>
<fr-CA>
- ...
</fr-CA>
<pt-BR>
- ...
</pt-BR>
<de-DE>
- ...
</de-DE>

### itch.io

...

### RuStore

- ...
```

- The heading is a `gv`, with `sv` and `mg` on the line under it. `sv` goes on that line whether it
  moved or not - it is the only thing here that answers which SDK the release shipped against
- The only release in the file, directly under `# Changelog` - see "One version at a time"
- **Each block is written separately for its own reader**, not trimmed from another one - they are
  pasted as they are into different places

| Block | Pasted into | Reader | Form | Limit |
|---|---|---|---|---|
| Technical | GitHub Releases, `bullet-hero/releases` | the author, contributors, curious players | a flat list, current rules below | 10 lines |
| Steam (en) | the Steam news post, English | a player | short paragraphs or a list, plain text - no markdown, Steam uses its own BBCode | about a screen |
| Steam (ru) | the same post, Russian | the same, in Russian | the same | about a screen |
| Steam (zh) | the same post, Simplified Chinese | the same, in Chinese | the same | about a screen |
| Steam (zh-Hant) | the same post, Traditional Chinese - GENERATED from Steam (zh) with OpenCC `s2twp`, as `Helpers/Localization/zh_hant.py` does, never written by hand | the same, in Traditional Chinese | the same | about a screen |
| Steam (ja) | the same post, Japanese | the same, in Japanese | the same | about a screen |
| Steam (ko) | the same post, Korean | the same, in Korean | the same | about a screen |
| Steam (es) | the same post, neutral Spanish, pasted into BOTH "Spanish - Spain" and "Spanish - Latin America" | the same, in Spanish | the same | about a screen |
| Steam (fr) | the same post, French | the same, in French | the same | about a screen |
| Steam (pt) | the same post, Brazilian Portuguese, pasted into "Portuguese - Brazil" | the same, in Portuguese | the same | about a screen |
| Steam (de) | the same post, German, pasted into "German" | the same, in German | the same | about a screen |
| Google Play | release notes, all languages in one box: `<en-US>`, `<ru-RU>`, `<zh-CN>`, `<zh-TW>`, `<ja-JP>`, `<ko-KR>`, `<es-ES>`, `<es-419>`, `<fr-FR>`, `<fr-CA>`, `<pt-BR>`, `<de-DE>` | a player on a phone, in each language | plain text, lines starting with `- `, inside the language tags | **500 characters per language**, counted |
| itch.io | the devlog post | a player who follows the game | markdown | about a screen |
| RuStore | "What's new" of the version in the RuStore Console | a player on a phone, in Russian | plain text, lines starting with `- `, no tags | the console's own, counted |

**A Steam block is the four fields of a Steam event**, in the order the event form asks for them,
each one pasted into its own box:

| Field | Steam's box | Limit | What goes in |
|---|---|---|---|
| Title | Event title | 80 characters | `Bullet Hero gv X.Y.Z` - the same string in every language |
| Subtitle | Subtitle, shown at the top of the event page | **120 characters**, counted | what the release is, in a few nouns |
| Summary | Short description, shown in the event list | **180 characters**, counted | one sentence a player decides on |
| Body | Event description | about a screen | the paragraphs, as the table above says |

**The three Google Play texts are ONE block**, in the form the Play Console's release notes box takes
all languages at once: each language wrapped in its own tag - `<en-US>`, `<ru-RU>`, `<zh-CN>`, `<zh-TW>`, `<ja-JP>`, `<ko-KR>`,
`<es-ES>`, `<es-419>`, `<fr-FR>`, `<fr-CA>`, `<pt-BR>`, `<de-DE>`, in that order (the two Spanish tags carry the same neutral text, the two French tags the same French text, `<zh-TW>` is generated from `<zh-CN>` the way Steam (zh-Hant) is) - each tag on its own line, the text between them, nothing outside them. The whole block
is pasted into the console as it is. A language added to the game adds its tag here, spelled as the
Play Console's locale code.

**The Google Play limit is hard**: the console refuses 501. It applies to each language separately,
the text between one pair of tags, tags not counted. Count each language before handing it over and
say the counts. The Steam Subtitle and Summary limits are hard the same way.

**The RuStore block is one text in Russian**, in the form the RuStore Console's "What's new" box
takes it: lines starting with `- `, no language tags, nothing around them - the console takes one
text per version and has no locale to put a tag on. The whole block is pasted as it is. It is
written for RuStore, never copied out of the Google Play `<ru-RU>` tag: the same phone player, but
a separate paste, and a copy is a line that disagrees with itself the first time one side is
edited. A line that only holds for Google Play (a Play-only feature, "update from Google Play") is
rewritten for RuStore or dropped.

**The RuStore limit is the console's**: count the text before handing it over and say the count,
as for Google Play. Whoever first meets the number writes it into the table above.

**Every store block that takes a language exists in EVERY language the game ships** - `en`, `ru`,
`zh`, `zh-Hant`, `ja`, `ko`, `es`, `fr`, `pt` and `de` today, the set `DocsPublic/game/<lang>.yaml` has (`ls` it rather than trusting this line). `zh-Hant` is the one block not written: Steam (zh-Hant) and `<zh-TW>` are generated from the `zh` ones with OpenCC `s2twp`, then read for its known slips (`擴充套件` for "extend", `執行` for a program running).
A language added to the game adds a Steam block and a Google Play tag to the next release, and
this skill's template with it. Each one is written in its own language, not translated line by line.
itch.io and the Technical block stay English only; RuStore stays Russian only.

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

Steam, Google Play, itch.io, RuStore: what changed for the person holding the game - what they can do now,
what stopped breaking. No type names, no file keys, no internals; a number stays when a player feels
it (a frame time, a load time).

## Voice

Every root block is the author's voice, the `kostya-churakov-style` skill - load it before writing.
What it means here:

- No em dash. A spaced hyphen ` - ` in every position where a dash is required
- No period ending a bullet
- First person is allowed and normal. Marketing, praise and summarising flourishes are not
- A `zh` block follows the Chinese rules of `Assets/Addressables/TEXT-STYLE.md` section 8 instead of
  the hyphen rule: no dash of any kind and no spaced hyphen - `，`, `：` or a new sentence - full-width
  punctuation, no space between hanzi and Latin or digits, `你`, and every term from
  `DocsPublic/game/zh-glossary.md`
- A `ja` block follows section 9 of the same file the same way: no dash of any kind and no spaced
  hyphen, full-width `、。：`, `「」`, です/ます, no space between kana or kanji and Latin, every term
  from `DocsPublic/game/ja-glossary.md`
- A `ko` block follows section 10: ASCII punctuation and the spaced hyphen as in `en`, 합니다체 or
  해요체 by the block's reader, no bare particle after a Latin name, every term from
  `DocsPublic/game/ko-glossary.md`
- An `es` block follows section 11: the `en` punctuation rules (spaced hyphen, no guillemets, no
  closing period) over Spanish typography, `¿…?` and `¡…!`, neutral Spanish with `tú`, every term from
  `DocsPublic/game/es-glossary.md`
- An `fr` block follows section 14: the `en` punctuation rules (spaced hyphen, no guillemets, no
  closing period) with a no-break space before `? ! :`, French with `tu`, every term from
  `DocsPublic/game/fr-glossary.md`
- A `pt` block follows section 12: the `en` punctuation rules (spaced hyphen, no guillemets or curly
  quotes, no closing period) over Portuguese typography, Brazilian Portuguese with `você`, every term
  from `DocsPublic/game/pt-glossary.md`
- A `de` block follows section 13: the `en` punctuation rules (spaced hyphen, straight quotes, no
  closing period) over German typography, German for Germany with `du` lowercase, every term from
  `DocsPublic/game/de-glossary.md`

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

`DocsPublic/<lang>/docs/5_changelog/gv-X-Y-Z.md` for EVERY language DocsPublic has (`en`, `ru`, `zh`,
`ja`, `ko`, `es`, `fr`, `pt`, `de` today, `zh-Hant` generated from `zh` by `Helpers/Localization/zh_hant.py`) - the same file name in every language, written at once (DocsPublic's Rule 4), then checked with its `compare-translations`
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
- The folder's pages carry no `N_` prefix; `docs/5_changelog/index.md` is its landing page, and the
  sidebar lists the versions by itself - a release is a new file and nothing else
- **The last line is the two commits the release was built from**, as bare 8-character hashes with
  no link: the game's (`git rev-parse --short=8 gvX.Y.Z^{commit}`) and the SDK pointer at that tag
  (`git ls-tree gvX.Y.Z Assets/Plugins/BH.SDK`). One line per language, after a blank line:

  ```markdown
  Commits: game `c4bcbaea`, SDK `7bd90ff0`
  Коммиты: игра `c4bcbaea`, SDK `7bd90ff0`
  提交：游戏 `c4bcbaea`，SDK `7bd90ff0`
  ```

  The tag must exist first, so the line is added at stage 3, after
  the author commits and tags - the release commit cannot carry its own hash. `gv0.0.0` had no SDK,
  and `gv0.5.1`-`gv0.5.4` had neither a submodule pointer nor an `sv` tag, so those pages carry the
  game hash alone (`Commit: game ...`)

## One version at a time

**Each `CHANGELOG.md` holds the CURRENT release and nothing else.** Writing a release's section
deletes the previous one in the same edit - the root file keeps one `## gv X.Y.Z`, the SDK's one
`## sv X.Y.Z`. The history is git: every earlier text is in the file at its own tag
(`git show gv1.0.0:CHANGELOG.md`, `git -C Assets/Plugins/BH.SDK show sv1.0.0:CHANGELOG.md`), and
the player-facing history is the DocsPublic pages, which are never deleted - one per `gv` since
`gv0.0.0`, backfilled from the diffs between tags. The ones up to `gv0.3.4` are short history pages
rather than change lists, and stay that way.

- The file is a staging area for the texts pasted into the stores, not an archive. A second section
  in it is only something to scroll past, and the old one is already published everywhere it goes
- The SDK's `release.yml` cuts the section named by the tag, so the section must still be there on
  the tagged commit - it is, since the next release is what removes it
- A version that moved `sv` but not `gv`, or the reverse, still leaves its OWN file with one section:
  the file whose axis did not move keeps its last section until that axis moves
