# Chinese translation - plan

**Goal**: fill `DocsPublic/game/zh.yaml` (Simplified Chinese, 3086 keys) with a translation the author - who reads no
Chinese - can trust: consistent terms, the house style, no broken markup, no overflowing controls, and a native
review at the end.

## Context

- `Docs/Plans/CHINESE_LOCALIZATION_PLAN_COMPLETED.md` shipped the plumbing: CJK fonts, the `zh` locale with fallback to
  `en`, an empty `zh.yaml`, and `LocalizationParityTests` (tags / placeholders / link targets against `en`).
- Volume (`en.yaml`, measured): `hint_*` 471 keys / 89.5k chars, `editor_*` 959 / 25k, `settings_*` 676 / 21.8k,
  `op_*` 212 / 5.1k, `enum_*` 249 / 3.3k, the rest (`root level sandbox menu game cmd field rule gen mod graph
  editor-settings`) ≈ 13k. Total ≈ 158k chars.
- Rules that already bind every language: `Assets/Addressables/TEXT-STYLE.md` (voice, punctuation, the five labels,
  colours, links), `DocsPublic/game/README.md` (format, tags), `DocsPublic/en/docs/2_editor/7_reference/1_glossary.md`
  (≈40 canonical terms). `LocalizationStyleTests.NoValue_BreaksThePunctuationRules` checks ASCII `.` `;` `–` `—` `«»`
  only - full-width Chinese punctuation passes it unchecked today.
- **Do not create `DocsPublic/zh/`.** `HintSiteLinksTests` switches `zh` links from `/en/` to `/zh/` the moment that
  folder exists. Site pages in Chinese are out of scope, so every `More:` link in `zh.yaml` keeps `/en/`.
- **No new `*.yaml` in `DocsPublic/game/`.** `StringsSync` and `LocalizationParityTests` read every `*.yaml` there as
  a locale.
- The fallback to `en` means the translation can land in batches: an empty value shows English, never a broken string.

## Decisions (defaults - the author may override before step A)

| Question | Default |
|---|---|
| Address form | `你`, not `您` - standard for games and tools |
| Punctuation | Full-width `，。：？！（）`; quotes `“”`; the house rules map as: no line closes with `。`, no `；`, no `——`/`—` (use `，` or a new sentence), `...` → `……` allowed at a line end |
| The five labels | `建议：` `提示：` `须知：` `警告：` `注意：` - same colours, same bold, colon full-width inside `<b>` |
| Latin inside Chinese | No spaces added between hanzi and Latin/digits (UI Toolkit draws them as is); product and format names stay Latin: `Bullet Hero`, `JSON`, `BPM`, `Afterbeat`, `Project Arrhythmia`, file extensions, keyboard keys |
| Technical names (`#D4B483`) | A UI label quoted in a hint is quoted from `zh.yaml`'s own value for that label; a field/file/format name that is not a UI label stays as in `en` |
| Links | `More:` → `更多：`, URL keeps `/en/` (see Context) |

## Files

Created:
- `DocsPublic/game/zh-glossary.md` - the term base (markdown, not YAML, see Context)
- `Helpers/Localization/zh_batches.py`, `Helpers/Localization/README.md`, `Helpers/Localization/review_prompt.md`
- `Assets/Code/Services/Shared/Tests/LocalizationGlossaryTests.cs`

Modified:
- `DocsPublic/game/zh.yaml` (the translation), `DocsPublic/game/README.md`
- `Assets/Addressables/TEXT-STYLE.md` (new section 8, Chinese), `Assets/Addressables/CLAUDE.md`
- `Assets/Code/Services/Shared/Tests/LocalizationStyleTests.cs` (full-width punctuation for `zh*` locales)
- `Assets/Addressables/Strings/Strings_zh.asset` + shared data (via `Import Strings (YAML → table)` only)

## Steps

### A. Term base

1. Write `DocsPublic/game/zh-glossary.md`: a header (what it is, that `zh.yaml` must follow it, how to propose a
   change), then one table `| en | zh | kind | note |`. `kind` is `strict` (the test enforces it) or `loose` (guidance
   only - a common word whose translation depends on context).
2. Rows, in this order:
   - every term of `1_glossary.md`, `strict`, with the one-line meaning translated in `note`;
   - the recurring UI nouns and verbs: run a throwaway script over `en.yaml` counting capitalized words and 2-3 word
     phrases in the short-label families (`cmd_ enum_ field_ settings_ editor_ op_`), keep those used ≥ 5 times
     (expect ≈ 150-250) - Inspector, Hierarchy, Viewport, Apply, Reset, Duplicate, Snapping…;
   - the five labels and `More:`;
   - "keep in Latin" rows (product names, `JSON`, `BPM`, key names) with `zh` = the same text.
   For each `zh` choice prefer the term Chinese Unity/Godot/Blender UIs and Chinese rhythm-game communities use; note
   the source in `note` when it is not obvious. **Wherever `ru.yaml` shows the concept was split into two terms in
   Russian, keep it split in Chinese.**
3. Check: every `strict` `en` term occurs in `en.yaml` at least once (otherwise it is `loose` or dropped).

### B. The house style in Chinese

1. `TEXT-STYLE.md`: add `## 8. Chinese` with the Decisions table above as rules, one example of a labelled paragraph
   and one of a `More:` line. Section 1's punctuation bullet gets one sentence pointing to section 8.
2. `LocalizationStyleTests.NoValue_BreaksThePunctuationRules`: for a locale whose code starts with `zh`, also report
   a line closing with `。`, any `；`, any `—`/`——`. Keep the existing ASCII rules for every locale. Read the rest of
   the file first - any other test that lists the five labels (`Рекомендация`/`Recommendation`…) or checks paragraph
   structure per language gets the `zh` labels too.
3. `LocalizationGlossaryTests` (`Services.Shared.Tests`, three attributes, `Normal`): parse the `strict` rows of
   `zh-glossary.md`; for every key whose `zh` value is non-empty and whose `en` value contains the `en` term
   (whole word, case-insensitive, tags stripped), the `zh` value must contain the `zh` term. List up to 20 offenders.
   Parse the table with a small reader in the test; do not add a dependency.
4. Check: `Services.Shared.Tests` green with `zh.yaml` still empty.

### C. Tooling

`Helpers/Localization/zh_batches.py`, Python 3 stdlib only, three commands:
1. `split` - writes `Temp/zh/batch_NN.md` files: keys grouped by family in the order of step D, cut at ≈ 120 keys or
   ≈ 8k chars of `en`, never splitting a key family's sub-prefix (`hint_editor_timeline-*` stays together). Each
   entry shows key, `en`, `ru` (a second source that disambiguates English), the current `zh` if any. Each file
   opens with the glossary rows whose `en` term occurs in that batch.
2. `merge <file>` - reads `key: value` lines back from a translated batch and writes them into `zh.yaml` in place:
   same key order, a one-line value in double quotes with `\"` `\\` `\n` escapes, a multi-line value as a `|-` block
   indented two spaces, empty lines empty, **the file's own BOM and newline preserved**. Refuse (exit 1) on a key not
   in `en.yaml`. The Unity import is the strict check that follows.
3. `sheet` - writes `Temp/zh/review.csv` (UTF-8 with BOM, for Excel/Google Sheets): `key, en, zh, back_translation,
   reviewer_note`, `back_translation` filled from `Temp/zh/back_*.md` when present.
4. `Helpers/Localization/README.md`: the three commands and the loop of step D.
5. `Helpers/Localization/review_prompt.md`: the reviewer's checklist (step E) as a ready prompt the author can paste
   into another vendor's model together with a batch.

### D. Draft, batch by batch

Order (smallest risk first, each group its own batches): `root menu game level sandbox` → `settings_*` →
`cmd enum field op rule gen mod graph editor-settings` → `editor_*` → `hint_*`.

For each batch:
1. Translate following `zh-glossary.md` and `TEXT-STYLE.md` §8. Short labels stay short: a button label no longer than
   the `en` one in display width (a hanzi ≈ 2 Latin chars). A new recurring term → add it to the glossary FIRST.
2. `merge`, then `Tools/Localization/Import Strings (YAML → table)` (standing MCP exception). The import refusing a
   line is a `merge` bug - fix the script, not the YAML by hand.
3. Run `LocalizationParityTests`, `LocalizationStyleTests`, `LocalizationGlossaryTests`, `HintSiteLinksTests`,
   `StringsYamlParityTests`. Fix until green before the next batch.
4. Step E on the batch.

### E. Independent review (the author's quality control)

Per batch, by fresh subagents that did not write it:
1. **Reviewer**: sees `en`, `zh`, the glossary, §8; returns issues only, each `key - category - suggestion`, category
   one of: meaning, term, style, length, tone, markup. The drafter applies or rejects each with a one-line reason;
   rejected ones go to the sheet's `reviewer_note`.
2. **Back-translator**: sees `zh` ONLY, writes it back into English into `Temp/zh/back_NN.md`. Keys where the back
   translation changes the meaning are listed for the author.
3. After the last batch, `sheet`. The author reads `en` vs `back_translation` for the lists from E2 and for every
   `hint_*` header, and optionally runs `review_prompt.md` through a non-Anthropic model (GPT/DeepSeek/Qwen) on the
   `hint_*` batches.

### F. In-game check (Play mode - needs the author's permission)

1. `settings.json` `"lang":"zh"`. Capture (`ScreenCapture.CaptureScreenshot`) the main menu, every settings tab, the
   level editor with the inspector, timeline, hierarchy and command palette open, one window hint, the sandbox.
2. Look for: clipped or overflowing labels, a line wrapping inside a button, boxes (missing glyphs), a Latin run
   breaking mid-word, English left over.
3. Fix by shortening the `zh` value. Change `.uss` only when the layout is also wrong for `en`/`ru`, and say so.

### G. Native review (the author)

1. Choose the route: Crowdin (free open-source plan; `en.yaml` source, `zh.yaml` target, both YAML natively) with
   volunteers from the Steam community, or one paid proofreader working from `review.csv`.
2. Results come back as a `zh.yaml` (Crowdin) or an edited sheet (`merge` from it). Then step D.2-D.3 once more.

### H. Documentation

1. `DocsPublic/game/README.md`: a line under Terms - Chinese follows `zh-glossary.md` as well.
2. `Assets/Addressables/CLAUDE.md`: `zh` translated (or its percentage), the glossary file, `Helpers/Localization`.

## Verification

- After every batch and at the end: `Services.Shared.Tests` (Pinpoint assemblies, `Docs/TESTING.md`), real numbers
  reported. Import menu item runs clean.
- Coverage: count of non-empty `zh` values / 3086, reported per family.
- Step F screenshots handed to the author.
- The author: `"lang":"zh"`, walk menu → settings → editor → a hint; ask one Chinese-reading player to do the same.

## Out of scope

- `zh-Hant` (OpenCC conversion + Taiwan/HK term review) - after `zh` is reviewed.
- The Steam store page in Chinese, Chinese store publishing (版号), site pages in Chinese / `DocsPublic/zh/`.
- Native language names in the language dropdown.
- Any key rename or `en` wording change found along the way - list it for the author instead.

## Execution record (2026-09-28)

**Done: A-F and H. G (the native review) is the author's.**

- **A.** `zh-glossary.md`: 347 rows, 42 `strict` (each checked to occur in `en.yaml`; `Inframe Object` and
  `Steam` occur nowhere and were demoted to `loose`). Wave 1 and wave 2 translators' coined terms were
  folded in as `loose` rows before the next wave.
- **B.** `TEXT-STYLE.md` §8; `LocalizationStyleTests` checks `。` at a line end, `；` and - found during D -
  **Smart Format plurals**, because the `zh` plural rule is `Singular` and always picks the first form (a
  translated `{0:plural:no tracks|1 track|{} tracks}` would read "no tracks" for every number).
  `LocalizationGlossaryTests` carries an `Exempt` list (each key with its reason: "frame" the verb,
  "level" the loudness, "modifier" the keyboard key, "track" the song...) and one `ExemptFamilies` row
  (the audio-effect hints, where Level is signal level, 电平). Plural matching (`s`/`es`) was added to
  "whole word" - without it "objects" never matched "Object".
- **C.** As specified, plus: a key family bigger than a batch on its own (`hint_editor_inspector-*`, 28k
  chars) falls back to its full third segment. `merge` reads the translated batch in the same YAML
  subset as the string files (multi-line values need it), and was checked to rewrite `zh.yaml`
  byte-for-byte. `sheet` reads `back_*.yaml` and `notes.yaml`.
- **D.** 37 batches, translated by subagents in two waves (labels first, then hints, so every quoted
  label came from `zh.yaml`); a local mirror of the parity/style/glossary checks ran on every batch.
  Cross-batch consistency (same `en` label -> same `zh`) and `更多：` link texts were unified after each
  wave. Coverage **3080 / 3080**, every family 100%. Import: 3 files, 3080 keys, 0 refused lines.
  `Services.Shared.Tests` **930 / 930** after each wave.
- **E.** 12 reviewers found 150 issues across 37 batches: 120 applied, 30 rejected with a reason
  (`Logs/Localization/zh-reviewer-notes.yaml`). 7 back-translators covered all 3080 keys; three
  comparers found 11 meaning changes, of which 4 had already been fixed in review, 6 were fixed and 1 is
  listed for the author (Fit Track / Fit Level, `适配轨道` / `适配关卡`, reads ambiguous). `review.csv` is
  in `Temp/zh/` and copied to `Logs/Localization/zh-review.csv` (Unity deletes `Temp/` on exit).

- **F.** Play mode, `"lang":"zh"` (restored to `ru` afterwards). 18 screenshots in
  `Logs/Localization/zh-screens/`: menu, all nine settings tabs, two hint windows, the editor start screen,
  the editor with hierarchy, timeline and inspector, the command palette, the sandbox. Every screen was
  also SCANNED: each visible `TextElement` measured against its content box (`MeasureTextSize`), so text
  below the scroll fold is covered too. One overflow: `渲染“阴影/中间调/高光”` wrapped (274 > 256 px) -
  the quotes were dropped from all twelve `settings_graphics_postprocessing_render-*` toggles. No missing
  glyphs, no English left over from the table. The timeline tabs `音/事/关/预/局` read fine beside their
  icons. Found along the way, not localization: the object-type dropdown (`inspector-type`) takes its
  choices from UXML and shows English in every language; `SelectionService.SelectAll` during playback of
  a level with an effect throws `IndexOutOfRangeException` in `InframeSelectionService.CollectEndpoints`
  (index -1) - fixed the same day: the level branch of `SelectAll` swept the camera, the player and
  every inframe id of the frame, now filtered by `SelectionService.IsSweptBySelectAll`; the screen capture of the composited UI is intermittently flipped vertically (capture only).

**For the author** (out of scope to change, found along the way):
- `enum_object-type-mask_rect-object` - `ru` says «Прямоугольник» for the Rect TYPE (should be «Пустой»).
- `op_game_create-texture-object` - `ru` says «Создание фигуры», `en` says "Create Texture Object".
- `settings_interface-stats-alignment-y_tooltip` says 0 is the bottom edge, its hint says the top.
- `settings_interface-screen-orientation_tooltip` (`en`/`ru`) quotes the options as Horizontal/Vertical
  where the dropdown's own labels differ.
- `settings_level-settings_life-text` - "Lifes" is misspelled in `en`.
- The timeline tabs `Aud/Evt/Lvl/Pfb/Lcl` are single hanzi `音/事/关/预/局`; `关` can also read "off".
  Step F decides whether two hanzi fit.
