# Docs values - one owner per number

> **Status:** designed, not started. Blocked on the website side: `bullet-hero/frontend` must ship the
> `{{v:...}}` / `{{ui:...}}` substitution first (task written 2026-10-02, executed in a separate
> session). Do not migrate a single page before that build is live - an unsubstituted placeholder on
> the site is worse than a stale number.

## Why

The public docs copy the same number into many pages and three languages each, and copies drift
silently. Found on 2026-10-02 alone: `4_craft/3_difficulty-curve` said a knockback lasts 0.2 s while
`1_game/6_avatar` and `AvatarRules` say 0.15 s; `Docs/Architecture/AVATAR_MOVEMENT.md` carried a
hitbox scale of 0.4 against 0.3; `Docs/Bots/README.md` counted i-frames as 12 against 18; a settings
hint described a 64-square body for a 25-square one. Every one of them was a hand copy of a value
that has one real home.

The decision (author, 2026-10-02): **the website substitutes values at build time** from one file,
the pages carry a reference instead of the value. Obsidian shows the raw placeholder; accepted.
Internal docs (`Docs/`, every `CLAUDE.md`) do NOT use placeholders - they name the code constant
instead (`AvatarRules.DashDistance`), which is the same principle without a renderer.

## The contract with the website

- `DocsPublic/values.yaml` - flat dotted keys, `key: value` one per line, `#` comments. Quoted value
  = string, inserted verbatim; unquoted = number, formatted per page locale (`ru` decimal comma).
  It lives at the content root, NOT in `game/`, because the game reads every `game/*.yaml` as a
  language file.
- `{{v:<key>}}` - a value from `values.yaml`.
- `{{ui:<key>}}` - the UI label from `game/<lang>.yaml` of the page's own language, tags stripped.
- `\{{` - literal.
- Unknown key = the site build fails with file:line.

Confirm the syntax against what the frontend session actually shipped before step 2; if it deviates,
this plan follows the frontend, not the other way round.

## Steps

### 1. `DocsPublic/values.yaml`

Keys, kebab-case after the dot, grouped by owner:

- `version.gv`, `version.sv` (strings), `version.mg` (number).
- `avatar.*` - every row of the tables in `en/docs/1_game/6_avatar.md` and `7_damage.md`: move speed,
  dash speed / time / distance / cooldown / invulnerability, shortest dash, knockback speed /
  duration / distance, damage timeout, body size, hitbox radius, appear/disappear time, size
  influence, turn speed, arrival distance, health loss / recovery display times, grid side, ghost
  opacity where the page states one. Read the values off the current pages, which are verified.
- Everything else a page states that has a code owner and appears on more than one page or in more
  than one product area: autosave interval and copies, backup count, fps range, timeline cap, image
  size caps, archive size limits per publish profile, launch-argument ranges, reflex look-ahead,
  checkpoint rewind ramp. Grep `DocsPublic/en` for digits; a number stated once, on its owner page,
  and owned by nothing in code may stay literal.

### 2. Tests (EditMode, `Assets/Code/Services/Shared/Tests/`, next to `HintSiteLinksTests`)

One new fixture, `DocsValuesTests`, with the three attributes and its own reading of the YAML (the
same strict line shape `StringsYamlParityTests` uses; no YAML library):

- **Avatar**: every `avatar.*` key equals its `AvatarRules` / `ShatterGridMath` / `AvatarController`
  constant (a table from key to `() => constant`, float compare with a tolerance). This makes
  `values.yaml` the documented source of truth the game is built to match, replacing the role the
  page had.
- **Versions**: `version.gv` == `PlayerSettings.bundleVersion`, `version.sv` == the SDK csproj
  `<Version>`, `version.mg` == `ModelGenerations.Current`.
- **Resolution**: every `{{v:...}}` in `DocsPublic/{en,ru,zh}/**/*.md` names an existing key, every
  `{{ui:...}}` names a key present in that language's `game/<lang>.yaml`. Same check the site does,
  but it fails in the game repo before a push.
- **Parity**: a page carries the same multiset of `{{v:...}}` keys in every language.
- **No naked owned value on the owner pages**: in `6_avatar.md` / `7_damage.md` (all languages) every
  table value cell is a placeholder.

Then delete the literal pins in `BH.SDK/Tests/AvatarRulesTests.cs` that duplicate `values.yaml` -
ONLY those; keep the derivation checks (distance = speed x time, etc.). The SDK is public and cannot
read `DocsPublic`, so the cross-check lives on the game side by design.

### 3. Migrate the pages, en + ru + zh together

- `1_game/6_avatar.md`, `7_damage.md`: every number to `{{v:avatar.*}}`.
- Every other page restating an avatar number: a link to `[[6_avatar]]` / `[[7_damage]]` where the
  number is incidental, a placeholder where the sentence needs it (`4_craft/3_difficulty-curve`
  first).
- Versions: wherever a page states the CURRENT version, `{{v:version.*}}`. A version named as an
  event ("since gv 1.0.0") stays literal.
- The step-1 "everything else" values.
- UI labels (`{{ui:...}}`) are a SEPARATE, later pass: there are thousands of backticked labels and
  the gain per label is smaller. Do it per folder, after the numbers have settled, and only where
  the label is a real UI string (a key exists), never for a code identifier.

Run `compare-translations` on every touched page.

### 4. Make the rules say it

- `DocsPublic/CLAUDE.md` rule 5: the avatar's numbers are defined in `values.yaml` (no longer "on
  these pages"); a number with an owner is written as a placeholder; the syntax in one line.
- `DocsPublic/.claude/skills/bullet-hero-text-style/SKILL.md` checklist: "a number with an owner is a
  `{{v:...}}`"; `compare-translations`: placeholders must match across languages.
- `DocsPublic/en|ru|zh/notes/writing-pages.md`: the syntax for contributors, with `\{{` shown.
- `.claude/skills/version-bump/SKILL.md` and `Docs/VERSION-BUMP.md`: a bump writes `version.*` in
  `values.yaml` (replaces "edit the version lines in DocsPublic"); `DocsValuesTests` fails if it was
  forgotten.
- Root `CLAUDE.md` map row for the avatar: `values.yaml` is the source of truth, the pages render it.

## Verification

- `DocsValuesTests` green; `StringsYamlParityTests`, `HintSiteLinksTests` still green.
- Site build (frontend repo) green against the migrated content; spot-check `/docs/game/avatar` in
  en/ru/zh: numbers present, `ru` with decimal commas.
- Change one value in `values.yaml` locally: the test names the mismatching constant.
