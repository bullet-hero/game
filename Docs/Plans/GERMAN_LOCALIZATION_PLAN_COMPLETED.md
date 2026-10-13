# German localization plan

**Goal**: the game ships German (`de`) as a translated UI language: a fully translated `DocsPublic/game/de.yaml`,
the public site in German (`DocsPublic/de/`, `frontend/de.yaml`), hint links on `/de/`, and the same test locks
`es`/`ko` have. Runs **in parallel with `Docs/Plans/PORTUGUESE_LOCALIZATION_PLAN.md`** (another session); the shared
files are reconciled at the end (step I).

## Context

- Template: commit `674c6dfc` ("add spanish translation") and `Docs/Plans/SPANISH_LOCALIZATION_PLAN_COMPLETED.md` -
  read it including its execution record; every trap there applies. German is **the Spanish run with `es` -> `de`**:
  no fonts step, nothing CJK. `KOREAN_LOCALIZATION_PLAN_COMPLETED.md` carries the generic traps.
- Scope decided by the author: plumbing + full UI translation + full site. Address: **`du`**.
- Already there, measured (no change needed):
  - `Assets/Code/Core/Services/LocalizationService.cs:56` maps `SystemLanguage.German` -> `"de"`.
  - Smart Format `PluralRules.cs:57` `{"de", DualOneOther}` = the `en` rule: `de` copies `en`'s three-form shape
    (`{0:plural:keine Spuren|1 Spur|{} Spuren}`).
  - `batches.py` is generic (`batches.py de split|merge|sheet`); `split` needs `de-glossary.md` first.
  - `HanScript.Tag("de")` null. SDK level text has no language list - nothing in BH.SDK. No Rule 11 bump, no asmdef.
- To verify in B (fontTools cmap, as the PT plan did): every Latin source in `Assets/Art/Fonts/Sources` covers
  `ä ö ü ß Ä Ö Ü`. Expected yes (Latin-1); if a decorative preset lacks one, report it, do not add fonts.
- `LocalizationStyleTests` collisions: German `„…"` and `»…«` quotes are refused - straight quotes; no `–`/`—`, no
  `;`, no line ending in `.`. `IsCjk` must NOT include `de`.
- `HintSiteLinksTests` flips to `/de/` the moment `DocsPublic/de/` exists: translate with `/en/` links, switch in F7.
- **Main risk: length.** German runs ~30-35% longer than `en` with long compounds, and UI Toolkit does not hyphenate.
  Buttons, tabs, column heads, inspector field labels: shorter synonyms or accepted abbreviations; never wider than `en`
  where it can be avoided.
- **Permissions (Rule 7)**: Unity mutations (locale/table creation, `execute_code`, `CommunityLink_docs.asset`, Play
  mode) need the author's OK; `Import/Export Strings` and test runs are standing exceptions. Ask once per group (C1-C2,
  F8, G), proceed with the rest meanwhile. Never commit (Rule 2), DocsPublic included.

## Parallel run with Portuguese - rules for both sessions

- **One Editor, one mutation at a time.** Before any `execute_code`, test run or menu item, check the Editor is not
  busy (`get_test_job` / editor state). A `.cs` edit by either session restarts or kills the other's test run
  (memory: never edit `.cs` during a test run) - batch `.cs` edits, run tests right after.
- **`Export Strings` rewrites every YAML from the table** - it would wipe `pt.yaml` values the PT session merged but
  has not imported. In this run: always `Import Strings` immediately before any `Export`; prefer Import-only after C3.
  `batches.py de merge` writes only `de.yaml` - safe.
- **Section numbers are not reserved.** Write German as `## 13. German` in TEXT-STYLE and `## 9g. German` in
  LOCALIZATION.md (PT keeps 12/9f per its plan); step I renumbers if the order on disk differs.
- Shared files, edited additively only (append a line/row/case, never reorder or reformat): `Strings.asset`,
  `Localization-Locales.asset`, `AddressableAssetSettings.asset`, `SiteLinks.cs`, `CommunityLink_docs.asset`, the five
  test files, `TEXT-STYLE.md`, `LOCALIZATION.md`, the three CLAUDE.md files, `Helpers/Localization/*`,
  `changelog/SKILL.md`, DocsPublic language lists / `style-guide` pages / `bullet-hero-text-style`, `zh-Hant`
  regeneration. Re-read each file right before editing it (the other session may have changed it).

## Decisions

| Question | Choice |
|---|---|
| Address | `du`, lowercase (not `Du`); imperative `Klicke`, `Ziehe`, `Wähle`; never `Sie`, never `ihr` for the player |
| Buttons, menu items | Infinitive (`Speichern`, `Übernehmen`, `Löschen`); command tooltips in `editor_*` infinitive too (ES run's final choice) |
| Capitalisation | Sentence case as German grammar has it: first word + every noun capitalised; no English Title Case |
| Vocabulary | Standard German software vocabulary (`Datei`, `Einstellungen`, `Speichern`, `Maus`, `Bildschirm`); no Austrian/Swiss variants; `ß` used (not `ss`) |
| Loanwords | Glossary decides; follow Unity's German UI and DE rhythm-game communities: `Ebene` (layer), `Keyframe`, `Zeitleiste`, `Prefab`, `Hitbox`, `Beat` |
| Punctuation | Straight quotes; `...` as `en`; no closing `.`, no `;`, no dashes (spaced ` - `) |
| Five labels | Match `en`'s exact label set from TEXT-STYLE §2, same colours, bold, colon inside `<b>` (candidates `Empfehlung:` `Tipp:` `Gut zu wissen:` `Warnung:` `Vorsicht:` - confirm against §2 and the `es` set) |
| `More:` | `Mehr:` |
| Plurals | `en` shape: zero/one/other |
| Compounds | Joined or hyphenated per Duden (`Level-Editor` acceptable, `Leveleditor` preferred in glossary - glossary decides once) |
| Native name in dropdown | `CultureInfo` output (expected `Deutsch (de)`), pinned after checking in the Editor |
| Stores | Steam: one `Steam (de)` block -> "German". Google Play: `<de-DE>` |

## Files

Created:
- `Assets/Addressables/Localization/German (de).asset`, `Assets/Addressables/Strings/Strings_de.asset`
  (+ Addressables group `Localization-String-Tables-German`)
- `DocsPublic/game/de.yaml`, `DocsPublic/game/de-glossary.md`, `DocsPublic/frontend/de.yaml`, `DocsPublic/de/**`
- `Docs/Plans/GERMAN_LOCALIZATION_PLAN.md` (this plan)

Modified (main): `Assets/Code/Services/Shared/Build/SiteLinks.cs`, `Assets/Settings/Build/CommunityLink_docs.asset`,
tests `Shared/Tests/{LanguageLabelsTests,HanScriptTests}.cs`, `Services/Shared/Tests/{LocalizationGlossaryTests,
SiteLinksTests,CommunityLinkUrlTests}.cs`, `Assets/Addressables/TEXT-STYLE.md`,
`Helpers/Localization/{README.md,review_prompt.md,batches.py docstring}`, docs in H.

## Steps

Each step mirrors the same-letter step of the Spanish plan; only what differs is spelled out.

### B. Code and tests
- Font cmap check above.
- `LanguageLabelsTests`: `de`, `de-DE`, `de-AT` -> verify real `CultureInfo` output via a test run, then pin.
- `HanScriptTests`: `de` -> `Tag` null. `LocalizationStyleTests`: no change.

### C. The `de` locale (Unity)
1. *(permission)* `Locale.CreateLocale(new LocaleIdentifier("de"))` -> `German (de).asset`, `AddLocale`,
   `FallbackLocale` -> `English (en)`. One `execute_code`, `SaveAssets`, verify on disk. Coordinate with PT's C1.
2. *(permission)* `StringTableCollection` `e8e08775e57045841a1ff26de2b75100` `.AddNewTable(new LocaleIdentifier("de"))`;
   `Strings_de.asset` in its own Addressables group.
3. `Import Strings` then `Export Strings`: `de.yaml` has every key of `en.yaml`, empty; every other YAML (incl. a
   `pt.yaml` if present) line-set identical to before.
4. Pinpoint assemblies `Shared.Tests`, `Services.Root.Tests`, `Services.Shared.Tests` green.

### D. House style, glossary
1. `TEXT-STYLE.md` `## 13. German`, same table shape as §11, from Decisions; section 1's punctuation bullet extended.
2. `DocsPublic/game/de-glossary.md`: shape of `es-glossary.md` (`| en | de | kind | note |`), same `en` column, notes
   in German. Strict cells = what every inflected form shares (watch plural/case endings and umlaut plurals:
   `Ebene/Ebenen` fine, `Spur/Spuren` fine, `Rahmen` fine; `Datei/Dateien` -> `Datei`; umlauting plurals -> `loose`).
3. `LocalizationGlossaryTests`: `[TestCase("de")]`; check the shared `Exempt` list.
4. `Helpers/Localization/*`: name `de` beside `es`/`pt`; TEXT-STYLE §13.
5. Tests green with `de.yaml` empty.

### E. Translate the UI (`de.yaml`)
Spanish loop with `batches.py de`: split; subagent drafts with glossary + §13 + `en` + `ru`; short labels no wider
than `en`. Scratch checker per batch: parity/style/glossary tests plus `„"`/`»«`/`«»`, closing `.`, `Sie`/`Ihr`/`Ihnen`
as address, capitalised `Du`/`Dein`, English Title Case leftovers, `ss` where `ß` is due (`muss` is correct - check a
word list, not a regex), label length vs `en` (> 1.3x on keys under 25 chars flagged). Merge -> `Import Strings` ->
the five localization tests green per batch. Label consistency pass. Independent review + back translation
(`Temp/de/back_NN.yaml`, merge before the Editor closes). `sheet` -> `Temp/de/review.csv`. Coverage 100%.

### F. The site in German (`DocsPublic/`)
Follow `DocsPublic/CLAUDE.md`, load `bullet-hero-text-style` first.
1. `bullet-hero-text-style/SKILL.md`: a **German (`de`)** bullet; style points into every language's `style-guide`
   page (table column included).
2. `frontend/de.yaml`: every key of `frontend/en.yaml`; plural keys per `Intl.PluralRules('de')` (check in node,
   expected `one`/`other`); `meta.locale` `de-DE`.
3. `de/tags/*.md` - one per tag of `es/tags/`.
4. `de/` pages: mirror every `en/` file at the same path, from `en` with `ru` cross-check, folder-sized subagent
   batches; keep links, code, `{{v:…}}`, `{{ui:…}}`, tags, filenames; anchors rewritten by position; UI labels in
   inline code take their `de.yaml` value. Then `compare-translations` per folder.
5. Language lists: `DocsPublic/CLAUDE.md`, `README.md`, `compare-translations/SKILL.md`, `game/README.md`, notes pages
   enumerating languages in every language (`grep -rl "es-glossary\|Español\|Spanish" DocsPublic/en`), `notes/ai.md`.
   After touching `zh/`, rerun `Helpers/Localization/zh_hant.py`.
6. Frontend: `pnpm lint && pnpm build`, `0 unresolved wiki link(s)`; restore `content/` after.
7. Link switch in `de.yaml` `/en/` -> `/de/`, link texts -> German page titles, `Import Strings`, `HintSiteLinksTests` green.
8. `SiteLinks.SiteLanguages` += `"de"`; *(permission)* `CommunityLink_docs.asset` += `de` ->
   `https://bullethero.space/de/docs` through the Editor (`.claude/rules/unity-assets.md`, revert-and-reimport trap);
   `SiteLinksTests` `de`, `de-DE` -> `/de/download`; `CommunityLinkUrlTests` += `de`.

### G. In-game check *(permission: Play mode)*
`settings.json` `"lang":"de"`, restore after. Screenshots: main menu, settings tabs, editor (inspector, timeline tab
abbreviations, hierarchy, palette), a hint, sandbox, dropdown. Look for clipping and wrapping (main risk - German is
the longest language shipped), missing umlauts/`ß`, English leftovers. Fix by shortening `de` values; touch `.uss` only
if `en`/`ru` are also wrong. If the bullet-hero MCP is connected, drive editor/sandbox through it.

### H. Documentation (repo side)
- `Docs/Architecture/LOCALIZATION.md`: source list, file tree, ship list, fallback sentence, `## 9g. German (`de`)`.
- `Assets/Addressables/CLAUDE.md`, `Assets/Code/Services/Root/CLAUDE.md`, `Assets/Code/Shared/Localization/CLAUDE.md`
  where they list locales.
- `.claude/skills/changelog/SKILL.md`: `Steam (de)` block + table row ("German"), `<de-DE>` in the Google Play tag list
  and text, `de` in the shipped-language sentence, a voice bullet, the DocsPublic changelog list.

### I. Reconcile with the Portuguese run
Once both runs are on disk (or PT is still mid-way - then reconcile what exists and note the rest in the record):
1. `git diff` every shared file listed above; check both languages are present, none lost to an overwrite
   (`Strings.asset` has both tables, `Localization-Locales.asset` both locales, Addressables both groups, `SiteLanguages`
   both codes, every test file both cases, `CommunityLink_docs.asset` both entries).
2. YAMLs: `pt.yaml` and `de.yaml` coverage counts match what each run reports; `Import Strings` then one `Export`
   leaves every YAML line-set identical.
3. Section numbering in TEXT-STYLE / LOCALIZATION.md and the section-1 punctuation bullet consistent; language order
   in every list identical (same order across CLAUDE.md files, DocsPublic lists, changelog skill, style-guide columns).
4. DocsPublic: `zh-Hant` regenerated once after both; frontend `pnpm build` once more.
5. Broad-enough final run: Pinpoint assemblies `Shared.Tests`, `Services.Root.Tests`, `Services.Shared.Tests`.
6. Rename plan -> `_COMPLETED` with an execution record (+ items for the author: open term choices, `en` source issues,
   conflicts found and how they were resolved).

## Verification

- After B, C, D, each E batch, F7-F8, I: Pinpoint assemblies `Shared.Tests`, `Services.Root.Tests`,
  `Services.Shared.Tests`; refresh and wait for the domain reload first; report real numbers.
- Coverage: non-empty `de` values / total keys = 100%.
- Site: frontend build clean; `/de/docs`, `/de/docs/game/controls`, a `5_changelog` page, a tag page open.
- G screenshots to the author.
- **Author by hand**: Play with `"lang":"de"` and with system language German (`"lang"` empty) - menu -> settings ->
  editor -> a hint -> `Mehr:` link opens `bullethero.space/de/…`; dropdown shows `Deutsch (de)`; scan buttons, tabs and
  inspector labels for clipping; site pages in a browser.

## Out of scope
Native review (author, from `review.csv`); `de-AT`/`de-CH` variants; store listings; old `CHANGELOG.md` blocks;
frontend repo changes; relaxing `LocalizationStyleTests` for German quotes; `en` wording fixes (list them); executing
the Portuguese plan itself.

## Execution record (2026-10-13)

**Done: B, C, D, E, F1-F5 (German side), F7, F8, H. Left to the final session by the author's call: test runs,
the Play mode pass (G) beyond the main menu, the frontend build (F6), the reconcile (I). Other languages' files
were not touched (the author's call), so German is NOT yet listed in other languages' notes pages.**

- **B.** `LanguageLabelsTests` `de`/`de-DE`/`de-AT` -> `Deutsch (...)` (expectation not yet confirmed by a run),
  `HanScriptTests` `de` -> null, `LocalizationGlossaryTests` `[TestCase("de")]`. Font cmap: every Latin source holds
  `ä ö ü ß Ä Ö Ü`; the capital `ẞ` is missing from AdventPro, Play, PressStart2P and RubikStorm, so §13 bans it.
- **C.** Locale `German (de)` (`FallbackLocale` -> `English (en)`), table `Strings_de` in its own group
  `Localization-String-Tables-German`. Done with one `execute_code` that imports ONLY `de.yaml`. The menu Import/Export
  were not used, because Export rewrites every YAML and the `pt`/`fr` sessions were editing theirs. `de.yaml` was
  created in the empty Export shape, then filled. Table and YAML: 0 differences.
- **D.** TEXT-STYLE §13, `de-glossary.md` (346 rows, same `en` column as `es`, 40 strict, no kind changes),
  helpers. Notes added after review: Speed is `Tempo` in short labels and `Geschwindigkeit` in prose; Shake is
  `Erschütterung`.
- **E.** 41 batches by 10 subagents, labels first (01-28), then hints (29-41) quoting labels from the merged
  file. Consistency pass: 35 keys. Independent review by 3 fresh subagents: 20 + 11 + 13 fixes (meaning: texture
  wrap, timeline fold, tutorial-elsewhere, HDR bandwidth; terms: Verbieten, Erschütterung, Credits). No back
  translation was done. Coverage 3631/3631, scratch checker 0 errors.
- **F.** 153 pages + 8 tags + `frontend/de.yaml` (`one`/`other`, `meta.locale` `de-DE`) by 8 subagents. Post-pass:
  217 backticked UI labels set to their `de.yaml` value (as `es` does), 13 anchors and 13 alias texts set to the
  German headings and titles. Language lists updated: `DocsPublic/CLAUDE.md`, `README.md`, `compare-translations`,
  `game/README.md`, `bullet-hero-text-style`. In the German copies only of `ai`, `cookie-policy`, `translating`,
  `writing-pages` and `style-guide`, German is listed (with its own `style-guide` section and column).
- **F7/F8.** Hint links on `/de/` (0 `/en/` left), link texts = German page titles. `SiteLinks.SiteLanguages` +=
  `de`, `CommunityLink_docs.asset` += `de` (through the Editor), `SiteLinksTests` `de`/`de-DE`,
  `CommunityLinkUrlTests` += `de`.
- **G (partial).** Play mode with `"lang":"de"` (restored to `ru`): log `Set UI locale: de`, main menu in German,
  no clipping.
- **H.** `LOCALIZATION.md` lists + §9g, `Assets/Addressables/CLAUDE.md`, changelog skill (`Steam (de)` block +
  row, `<de-DE>`, the voice bullet, the DocsPublic list).
- **Tests (one run before the review fixes):** `Shared.Tests` + `Services.Root.Tests` + `Services.Shared.Tests`:
  2260 run, 1 failure. `StringsYamlParityTests` failed on `pt.yaml` (3631 keys differ from the table: the PT
  session's YAML was not imported yet), not on `de`.

For the final session:
- Run the localization tests once `pt`/`fr` have imported. Confirm `Deutsch (de-AT)` against `CultureInfo`.
- Add German to the other languages' notes pages (`ai`, `cookie-policy` `bh_lang` row, `translating`,
  `writing-pages`, `style-guide` German section and column). The German copies show the shape. Then run the
  frontend `pnpm lint && pnpm build`.
- Section numbers are settled: §13 German, §12 Portuguese, §14 French; LOCALIZATION §9f `pt`, §9g `de`, §9h `fr`.

For the author:
- Native review: `Temp/de/review.csv` (Unity wipes `Temp/` on close; a copy is in the session scratchpad).
- Keyboard keys stay Latin (`Ctrl`, `Shift`), not `Strg`/`Umschalt`. One rule for every language, flip all or none.
- `Tempo` for Speed in labels collides with musical tempo (`Tap-Tempo`) in a rhythm game. Kept for width.
- `Auto` is `Automatisch` in 11 dropdowns. `Auto` is the shorter option if widths clip.
- `en` source issues the translators met: `menu_quit-window_description` "Are you want to quit game?";
  `field_common_tilling` "Tilling"; `editor_publish-failure-help_invalid-param` "the developer" (singular, against
  TEXT-STYLE §1); `hint_settings_graphics-resolution` "the display own resolution"; `editor_inspector-beat_open` "Beat
  window" vs the window title "Beat Grid"; `settings_interface-menu-background_tooltip` names the options in English
  in `en` and `ru`; `hint_settings_game-editor_body` vs the autosave hint on overwriting the level.
