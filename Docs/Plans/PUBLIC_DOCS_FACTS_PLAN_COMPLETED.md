# Public docs: facts, dedup and privacy — plan

## Goal

Every fact on every `DocsPublic/en/**` page (and its `ru` twin) matches the current code, the
public facts that live only in BH or SDK docs are carried into DocsPublic, the internal copies are
cut down to what a contributor needs, `PLAYER.md` lives in DocsPublic, and the game's privacy
policy is a public page the game links to.

## Context

`DocsPublic/` (submodule `bullet-hero-docs`, MIT) is the single public source of truth for the whole
Bullet Hero complex — see the root `CLAUDE.md`, "Public docs". It is published on
https://bullethero.space/ and has its own `DocsPublic/CLAUDE.md`, which governs every page written
there: page format, `en` + `ru` at once, the `bullet-hero-text-style` and `compare-translations`
skills in `DocsPublic/.claude/skills/`, and rule 5 "never invent facts".

The pages were written from the repo's docs, not re-checked against the code, and the repo's docs
drift (memory: comments drift, assets don't). The author's decisions:

- **Every fact is verified, and through subagents** — there are ~90 pages and thousands of claims.
- **`Assets/Plugins/BulletHeroSDK/Docs/PLAYER.md` moves into DocsPublic.** The avatar numbers are
  too important to have two copies; DocsPublic becomes their source of truth.
- **Three privacy policies, three subjects**: the game, the site, the server. The site's is
  `notes/privacy-policy` and stays. The game's is `Docs/PRIVACY-POLICY.md`, which has no public URL
  and is linked from nowhere — stores need one. The server's does not exist yet, and
  `DocsPublic/{en,ru}/docs/4_server/1_connecting.md` (en line 49) wrongly says the SITE's policy
  will describe accounts.

What this plan must not break: `notes/cookie-policy` and `notes/privacy-policy` are linked from the
site and are never renamed; the SDK repo builds headless without DocsPublic, so nothing in the SDK
may depend on a DocsPublic path.

## Files

Created:
- `DocsPublic/en/notes/game-privacy-policy.md`, `DocsPublic/ru/notes/game-privacy-policy.md`

Modified:
- `DocsPublic/{en,ru}/**/*.md` — wherever the audit finds a wrong fact
- `DocsPublic/{en,ru}/docs/1_game/6_avatar.md`, `7_damage.md` — PLAYER.md content
- `DocsPublic/{en,ru}/docs/4_server/1_connecting.md` — server privacy sentence
- `DocsPublic/CLAUDE.md` — rule 5 source list
- `Assets/Plugins/BulletHeroSDK/README.md`, `Docs/IDENTIFIERS.md`, `Docs/VERSIONING.md`,
  `Docs/BUILD_CLIENT.md` — cut to the contributor contract + links
- `Docs/Bots/README.md`, `Docs/LAUNCH-ARGUMENTS.md`, `Docs/Editor/*.md` — only if the audit finds
  restated public text
- `Assets/Code/Services/Shared/Build/SiteLinks.cs`, `Assets/Code/Services/Shared/Tests/SiteLinksTests.cs`
- Settings view that shows community links (find it: `grep -rn "SiteLinks\|OpenURL" Assets/Code/Services/Root/Views/SettingsView.cs`) and its UXML
- References to PLAYER.md: `CLAUDE.md` (map row "What is every avatar parameter"),
  `Assets/Plugins/BulletHeroSDK/Tests/AvatarRulesTests.cs`,
  `Assets/Code/GamePlayer/Bots/Reflex/Models/ReflexDecision.cs`,
  `Assets/Code/GamePlayer/Tests/ReflexSteeringTests.cs`, `Docs/Architecture/AVATAR_MOVEMENT.md`,
  `Docs/Bots/REFLEX_BOT.md`, `Docs/Issues/MOVEMENT_HISTORY.md`
- Root `CLAUDE.md` row "the shipped privacy policy"

Deleted:
- `Assets/Plugins/BulletHeroSDK/Docs/PLAYER.md` + `.meta`
- `Assets/Plugins/BulletHeroSDK/Docs/UGC-LICENSING-POLICY.md` + `.meta` (replaced by a README link)
- `Docs/PRIVACY-POLICY.md`

## Steps

### 1. Fact audit, DocsPublic → code

1. List the pages: `find DocsPublic/en -name "*.md"` — expect 1_game 12, 2_editor 52, 3_sdk 11,
   4_server 4, 5_contribute 4, notes 3, tags 8, plus `docs/index.md`, `0_quick-start.md`,
   `6_faq.md`, `download.md`.
2. Split into batches of at most 8 pages each (2_editor by its subfolders; 7_reference into two
   batches). Skip `5_contribute` and `tags` (they describe this repo, not the game) — check those
   two by reading them yourself.
3. Launch one `Explore` or `general-purpose` agent per batch, at most 10 in flight. Prompt each with:
   - the page list;
   - "Extract every checkable claim: a number, default, limit, range, field or key name, file name,
     extension, menu path, button label, shortcut, URL, version, behaviour statement. For each,
     find the code or asset that decides it in `C:\Projects\Unity\Bullet Hero` (the SDK is
     `Assets/Plugins/BulletHeroSDK`, UI labels are in `Assets/Addressables/Strings/Strings.csv`,
     presets are `.asset` YAML — measure the asset, never trust a comment).
     Return a table: page, line, claim, verdict CONFIRMED / WRONG / UNVERIFIABLE, real value,
     evidence file:line. Read-only.";
   - "Write the table to `<scratchpad>/facts/<batch>.md` and return only the WRONG and
     UNVERIFIABLE rows."
4. For every WRONG row launch (batched, ≤ 10 per agent) an adversarial re-check: "Try to prove this
   verdict wrong. Is the page right after all?" Keep only the WRONG verdicts that survive.
5. Fix each surviving WRONG in `en`, then run the `compare-translations` skill on the page so `ru`
   carries the same fact. Follow `bullet-hero-text-style`.
6. Each UNVERIFIABLE claim: reword to say it is unknown or planned (DocsPublic rule 5), or delete it
   when it adds nothing. Never guess a value.

### 2. Reverse direction, internal docs → DocsPublic

1. One agent per source document: `Assets/Plugins/BulletHeroSDK/{README.md,Docs/IDENTIFIERS.md,Docs/VERSIONING.md,Docs/UGC-LICENSING-POLICY.md,Docs/BUILD_CLIENT.md}`,
   `Docs/LAUNCH-ARGUMENTS.md`, `Docs/Bots/README.md`, `Docs/Editor/*.md`,
   `Docs/Other/geometrydashleveldesignguidelines.md`.
   Prompt: "List every fact a player, level author or SDK user would need that is NOT on any
   DocsPublic page (search `DocsPublic/en`). Ignore internals, history, why-it-was-built. Return
   fact + target page."
2. Add each fact to its target page, `en` then `ru` via `compare-translations`.

### 3. PLAYER.md moves

1. Take a token baseline of `Assets/Plugins/BulletHeroSDK/Docs/PLAYER.md` before touching it
   (memory `pointer-replacing-section-loses-facts`): every number, name and unit in one list.
2. Merge every item into `DocsPublic/en/docs/1_game/6_avatar.md` (movement, dash, hitbox, spawn,
   scaling) and `7_damage.md` (hits, invulnerability, lives). Tables are fine. `ru` via
   `compare-translations`.
3. Check the baseline: every item in the list now appears on one of the two pages. Report any that
   do not and stop.
4. Delete `PLAYER.md` and `PLAYER.md.meta`.
5. Repoint each reference listed under Files:
   - Code comments inside the SDK (`AvatarRulesTests.cs`) name the site URL
     `https://bullethero.space/en/docs/game/avatar` — the SDK builds without DocsPublic.
   - Everything in the game repo names `DocsPublic/en/docs/1_game/6_avatar.md`.
   - Root `CLAUDE.md` map row: keep the "source of truth, everything else is built to match it"
     wording, change the path.
6. `grep -rn "PLAYER.md" --include=*.cs --include=*.md .` (excluding `Library/`) returns nothing
   outside completed plans and histories.

### 4. Dedup

For each document in step 2's list, after its facts are in DocsPublic:
1. Take its token baseline.
2. Remove the text that only restates public facts; keep internals, invariants, procedures.
   Replace with a one-line link to the DocsPublic page (site URL inside the SDK repo, repo path in
   the game repo).
3. `UGC-LICENSING-POLICY.md`: delete; the SDK `README.md` links
   `https://bullethero.space/en/notes/ugc-licensing-policy`. Grep for other references to it first
   and repoint them.
4. SDK `README.md`: keep the title, license, one-paragraph description, install snippet if it has
   one, and a link to `https://bullethero.space/en/docs/sdk`.
5. Re-check each baseline: every item removed is either on a DocsPublic page or still in the file.

### 5. Privacy

1. Write `DocsPublic/en/notes/game-privacy-policy.md` from `Docs/PRIVACY-POLICY.md`, in the page
   format (`title`, `date` = today, `tags: [legal]`, H1 = title, first paragraph ≤ 200 chars) and
   the style skill. Keep every fact: version, effective date, contact email, package ids
   `com.vertoker.BulletHero` / `com.vertoker.Bullet-Hero`, the data list, the rights section.
   State that the site and the server have their own policies and link `[[privacy-policy]]`.
2. Write the `ru` twin with `compare-translations`.
3. In `DocsPublic/en/notes/privacy-policy.md` add one sentence linking `[[game-privacy-policy]]`
   next to its existing "does not cover the game" line; same in `ru`.
4. `DocsPublic/{en,ru}/docs/4_server/1_connecting.md`: the sentence about accounts and privacy now
   says the server will have its own privacy policy, written when the server exists.
5. Delete `Docs/PRIVACY-POLICY.md`; root `CLAUDE.md` row "the shipped privacy policy" → 
   `DocsPublic/en/notes/game-privacy-policy.md`.
6. `SiteLinks.cs`: add
   `public static string Note(string language, string name) => Base + SiteLanguage(language) + "/notes/" + name;`
   and `public const string GamePrivacyPolicy = "game-privacy-policy";`. Add a
   `SiteLinksTests` case: `Note("ru-RU", SiteLinks.GamePrivacyPolicy)` ==
   `https://bullethero.space/ru/notes/game-privacy-policy`, with the three mandatory attributes
   (`.claude/rules/tests.md`).
7. Add a "Privacy policy" link in Settings next to the existing community links, opened through
   `SiteLinks.Open(SiteLinks.Note(localization.Current, SiteLinks.GamePrivacyPolicy))`. The label is
   a new key `settings_about_privacy-policy` (grammar: `Assets/Addressables/CLAUDE.md` §3), added
   through the `localization-sync` skill. UXML placement per `.claude/rules/ui-toolkit.md`. If the
   settings screen has no natural spot, stop and ask the author where it goes.

### 6. DocsPublic `CLAUDE.md`

Rule 5 source list: add "the avatar's numbers are defined here (`docs/1_game/6_avatar`,
`7_damage`) — the game is built to match them".

### 7. The glossary becomes the public term list

`IN_GAME_DOCS_REMOVAL_PLAN.md` deletes the game's glossary tooling (`GlossaryTool.cs`, `Terms.tsv`,
the 32 `term_*` keys); from then on the site's glossary is the only list of terms, for players,
authors and every text written in either repo. It must be complete before that plan runs.

1. Read `Assets/Code/Services/Editor/Localization/Terms.tsv` and the `term_*` values (en, ru) in
   `Assets/Addressables/Strings/Strings.csv`.
2. For every term, check `DocsPublic/{en,ru}/docs/2_editor/7_reference/1_glossary.md` has it —
   same term, a definition that agrees with the code. Add the missing ones, fix the wrong ones
   (`bullet-hero-text-style`, `compare-translations`); the Russian term is the `term_*` ru value,
   so the game's UI and the glossary name things the same way.
3. The glossary's own intro paragraph says it is the canonical list of terms.
4. `DocsPublic/CLAUDE.md`: add a rule — "Use the terms of `docs/2_editor/7_reference/1_glossary`,
   in every language; a new term is added there first". The game repo's
   `Assets/Addressables/TEXT-STYLE.md` gets the same one line, pointing at the page.
5. Report to the author: number of terms in the TSV, number already on the page, number added.

## Verification

- `grep -rn "PLAYER.md\|PRIVACY-POLICY.md\|UGC-LICENSING-POLICY.md" . --include=*.md --include=*.cs`
  (excluding `Library/`, `Docs/Plans/*_COMPLETED.md`, `Docs/Issues/`) → nothing.
- DocsPublic site build, per `DocsPublic/CLAUDE.md` "Verification": copy the working tree into the
  frontend's `content/`, `pnpm lint && pnpm build` → `[content] 0 unresolved wiki link(s)`, no
  `both answer at`. Restore the submodule after.
- Tests, Pinpoint mode (`Docs/TESTING.md`): `SiteLinksTests`, `AvatarRulesTests`,
  `ReflexSteeringTests` — all pass, report numbers.
- SDK headless: `dotnet test` on `BH.SDK.csproj` still passes (memory `sdk-tests-run-headless-via-dotnet`).
- Manual for the author: open `/en/notes/game-privacy-policy` and `/ru/...` on a local site build;
  in the game, Settings → the privacy link opens the right language.
- Hand the author the scratchpad `facts/*.md` summary: how many claims checked, how many fixed.

## Out of scope

- Rewriting pages for style beyond the facts touched.
- `Docs/Issues/*` and `Docs/Plans/*` — records, never deduplicated.
- The server's privacy policy text (no server yet).
- The in-game guide removal and the string table migration — `IN_GAME_DOCS_REMOVAL_PLAN.md`,
  `PUBLIC_STRINGS_PLAN.md`.
- Committing, in either repo (rule 2).

## Execution notes (2026-09-25)

- **Audit:** 771 claims in 11 batches, every WRONG re-checked adversarially; about 40 facts fixed in `en` + `ru`.
  The largest classes: the frame origin still written 0-based on three editor pages, prefab copies described as
  written into the file (they are rebuilt on every load), audio formats beyond mp3/wav/ogg, and the UGC site
  grades drifting from `TrustedSourceCatalog` (the author ruled: the code is right).
- **Versions:** the pages said `gv/sv 1.0.0` while the build is `0.16.2`; they now say `0.16.2`, and the
  `version-bump` skill makes updating `download.md` and `3_sdk/5_versioning.md` part of every bump.
- **Server pages:** "levels are CC BY-NC" became "CC BY-NC by default, the author may pick another" (author's call).
- **Step 2 produced two new pages** the plan did not list: `docs/1_game/12_launch-arguments.md` (no public page
  held any argument) and `docs/2_editor/7_reference/15_panels.md` (the reference index promised one).
- **Step 4:** `Docs/LAUNCH-ARGUMENTS.md` and the SDK `README.md` were cut to the contributor part; the SDK's
  `IDENTIFIERS.md`, `VERSIONING.md`, `BUILD_CLIENT.md`, `Docs/Bots/README.md` and `Docs/Editor/*.md` are almost
  entirely internals, so they got a pointer to their public page instead of cuts.
- **Step 5.7 deviated by the author's choice:** Settings has no community links, so the privacy link sits inside
  the existing `settings_other_made-by` string (en and ru, per-language URL) rather than under a new key.
  `SiteLinks.Note` and `GamePrivacyPolicy` exist and are tested; the view opens the link through its existing
  https-only link handler.
- **Glossary:** all 32 `Terms.tsv` terms were already on the page with identical wording in both languages; 0 added.
