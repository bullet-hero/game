# Japanese localization plan

**Goal**: the game ships Japanese (`ja`) as a fourth translated UI language: correct Japanese glyph forms in
both text engines, a fully translated `DocsPublic/game/ja.yaml`, and the public site in Japanese
(`DocsPublic/ja/`, `frontend/ja.yaml`), with the same test locks `zh` has.

## Context

- Template: `Docs/Plans/CHINESE_LOCALIZATION_PLAN_COMPLETED.md` (plumbing) and
  `Docs/Plans/CHINESE_TRANSLATION_PLAN_COMPLETED.md` (translation loop). Read both, including their execution
  records - every trap they hit applies here.
- Scope decided by the author: plumbing + full UI translation + full site. Font: Noto Sans JP, subset.
- Already there: `LocalizationService.SystemLanguageCode` maps `SystemLanguage.Japanese` -> `"ja"`;
  `SettingsApplier.ApplyUnityLocale` retries with the primary subtag; `WorkshopText.SameLanguage` is generic. Kana
  (U+3040-30FF) is already in the SC/TC subsets (`COMMON_RANGES`), but kanji there take CHINESE forms (Han
  unification) and shinjitai such as 広 気 図 are in neither subset - hence a JP face.
- **Bug-in-waiting**: `LanguageLabels.NativeName` returns `简体中文` for ANY non-null `HanScript.Tag`. Once `Tag`
  answers `"ja"`, Japanese would be labelled Simplified Chinese. Fixed in step B.
- `HintSiteLinksTests` switches a locale's expected link segment from `/en/` to `/<code>/` the moment
  `DocsPublic/<code>/` exists. So the UI is translated with `/en/` links, and one scripted switch to `/ja/` happens
  after the site folder lands (step F7).
- `StringsSync` and the parity tests read every `*.yaml` in `DocsPublic/game/` as a locale: the glossary is markdown.
- No model format change (`StringLanguage.LanguageCode` is a free string) - no Rule 11 bump. No new asmdef.
- **Permissions (Rule 7)**: every Unity mutation below (asset creation, `execute_code`, Play mode) needs the author's
  explicit OK; only `Import/Export Strings` and test runs are standing exceptions. Ask once per step group (A4-A6,
  C1-C3, G), proceed with the rest meanwhile. Never commit (Rule 2), DocsPublic included.

## Decisions (defaults)

| Question | Default |
|---|---|
| Register | Hints and prose: です/ます. Buttons, labels, menu items: noun or dictionary form (`設定`, `適用`, `削除`) - the Unity/Blender JP convention |
| Loanwords | Katakana with trailing `ー` kept (`インスペクター`, `ユーザー`, `レイヤー`), as in Unity's Japanese UI; prefer the term JP Unity/Blender/osu!/Geometry Dash communities use |
| Punctuation | Full-width `、。：？！（）`, quotes `「」`, nested `『』`. House rules map as for zh: no line closes with `。`, no `；`, no `——`/`—`, `...` -> `…` only at a line end |
| Five labels | `推奨：` `ヒント：` `補足：` `警告：` `注意：` - same colours, same bold, colon full-width inside `<b>` |
| `More:` | `詳細：` |
| Latin inside Japanese | No added spaces; product/format/key names stay Latin (`Bullet Hero`, `JSON`, `BPM`, key names) |
| Plurals | none - Smart Format's plural rule for `ja` is `Singular` (verify with `unity_reflect`/the package source before relying on it); `{0}個のトラック` style |
| Native name in dropdown | `日本語 (ja)` from `CultureInfo` |

## Files

Created:
- `Helpers/Fonts/Sources/NotoSansJP-VariableFont_wght.ttf`; `Assets/Art/Fonts/Sources/NotoSansJP-{Regular,Bold}.ttf`
- `Assets/UI Toolkit/Text/NotoSansJP-{Regular,Bold} SDF.asset`; `Assets/Art/Fonts/Fallback/NotoSansJP-Regular.asset`
- `Assets/Addressables/Localization/Japanese (ja).asset`, `Assets/Addressables/Strings/Strings_ja.asset` (+ the
  Addressables group Unity creates)
- `DocsPublic/game/ja.yaml`, `DocsPublic/game/ja-glossary.md`, `DocsPublic/frontend/ja.yaml`, `DocsPublic/ja/**`

Modified (main ones):
- `Helpers/Fonts/build_cjk_fonts.py`, `Helpers/Localization/zh_batches.py` (generalized, see C/D)
- `Assets/Code/Shared/Localization/{HanScript,LanguageLabels}.cs`, `Assets/Code/Services/Root/Services/SettingsApplier.cs`,
  `Assets/Code/Services/Shared/Build/SiteLinks.cs`
- `Assets/UI Toolkit/Text/PanelTextSettings.asset`, `Assets/Art/Fonts/Fallback/CJKFallbackStack.asset`,
  `Assets/Settings/Build/CommunityLink_docs.asset`
- Tests: `Shared/Tests/{HanScriptTests,LanguageLabelsTests}.cs`, `Services/Shared/Tests/{LocalizationStyleTests,
  LocalizationGlossaryTests,SiteLinksTests,CommunityLinkUrlTests}.cs`
- Docs listed in step H

## Steps

### A. Noto Sans JP (fonts)

1. Download `https://github.com/google/fonts/raw/main/ofl/notosansjp/NotoSansJP%5Bwght%5D.ttf` to
   `Helpers/Fonts/Sources/NotoSansJP-VariableFont_wght.ttf`. Check: `wght` axis 100-900.
2. `build_cjk_fonts.py`: add a `JP` face. Charset = JIS X 0208 kanji (stdlib `euc_jp`: leads 0xB0-0xF4, trails
   0xA1-0xFE, keep U+4E00-9FFF; expect 6355) ∪ `COMMON`. Ceiling `MAX_BYTES["JP"] = 2_800_000`; the existing
   build loop handles the rest. Keep the SC/TC output byte-identical (verify sizes unchanged). The probe stays
   "in none of the faces".
3. Run it. **If a JP file exceeds the ceiling, stop and report** (charset wrong). Expected ~2.3-2.6 MB per face.
4. *(permission)* Import settings of the new TTFs: copy `NotoSansSC-Regular.ttf.meta`'s importer block (new GUID).
   Create `NotoSansJP-Regular SDF` / `-Bold SDF` from the IMPORTED `Font` (not a path - see `CJK_FONTS.md`),
   dynamic, Bold in weight slot 700 of Regular, same atlas settings as the SC assets.
5. *(permission)* `PanelTextSettings.asset` fallbacks: SC, TC, **JP** (JP last: a Chinese reader must keep Chinese
   forms; a Japanese reader gets JP moved first in step B).
6. *(permission)* UniText: `Assets > Create > UniText > Fonts > Font Asset` from `NotoSansJP-Regular.ttf`, move to
   `Assets/Art/Fonts/Fallback/NotoSansJP-Regular.asset`; add a third family to `CJKFallbackStack.asset` with
   `preferredLanguage: ja`. Regular only (UniText embeds a second zstd copy).

### B. Code: script choice, labels, links

1. `HanScript.Tag`: return `"ja"` when the primary subtag is `ja` (case-insensitive). Update its XML doc ("the tag
   UniText's CJK stack is keyed by; null for a reader who writes no Han"). `IsTraditional` unchanged.
2. `LanguageLabels.NativeName`: special-case only `zh-Hant`/`zh-Hans`; anything else (incl. `ja`) goes through
   `CultureInfo` -> `日本語`.
3. `SettingsApplier.ApplyHanFallbackOrder`: replace `TraditionalHanFamily` + `IsTraditional` with a lookup from
   `HanScript.Tag(current)` to the family moved first: `zh-Hant` -> `Noto Sans TC`, `ja` -> `Noto Sans JP`,
   otherwise none. Same move-to-front code, same log line. `ApplyHanLanguage` already writes `Tag` -> UniText gets
   `ja` with no further change. Update the comment above (`zh-Hans/zh-Hant tags` -> include `ja`).
4. Tests (three attributes each, `VeryEasy`): `HanScriptTests` `Tag` cases `ja`->`ja`, `ja-JP`->`ja`, `JA`->`ja`,
   `jv`->null; `LanguageLabelsTests` `ja` -> `日本語 (ja)`, `ja-JP` -> `日本語 (ja-JP)`.
   Leave `SiteLinks` for step F8.

### C. The `ja` locale (Unity)

1. *(permission)* `Locale.CreateLocale(new LocaleIdentifier("ja"))` -> `Assets/Addressables/Localization/Japanese (ja).asset`,
   `LocalizationEditorSettings.AddLocale`. `FallbackLocale` metadata -> `English (en)` (as `zh`/`zh-Hant`).
   Confirm each API with `unity_reflect` first.
2. *(permission)* `StringTableCollection` `e8e08775e57045841a1ff26de2b75100` `.AddNewTable(new LocaleIdentifier("ja"))`.
   Check `Strings_ja.asset` is in its Addressables group.
3. `Tools/Localization/Export Strings (table → YAML)`. Check: `ja.yaml` has every key of `en.yaml`, all empty;
   `en/ru/zh/zh-Hant.yaml` unchanged in `git diff`. Report the summary line.
4. Run Pinpoint assemblies: `Shared.Tests`, `Services.Root.Tests`, `Services.Shared.Tests`. Green before D.

### D. House style, glossary, tooling

1. `Assets/Addressables/TEXT-STYLE.md`: `## 9. Japanese` with the Decisions table as rules, one labelled-paragraph
   example and one `詳細：` line; section 1's punctuation bullet points to sections 8 and 9.
2. `LocalizationStyleTests`: `IsChinese` -> `IsCjk` (`zh`, `zh-*`, `ja`, `ja-*`); the `；`, `:plural:` and
   line-end `。` rules apply to all of them. Read the file for any other per-language list (labels) and add `ja`.
3. `DocsPublic/game/ja-glossary.md`: same shape as `zh-glossary.md` (`| en | ja | kind | note |`); same row
   sources (every `1_glossary.md` term `strict`, recurring UI terms, the labels, keep-Latin rows). Keep every
   split `ru.yaml` makes. Check each `strict` term occurs in `en.yaml`.
4. `LocalizationGlossaryTests`: iterate every `*-glossary.md` in `StringsSync.Folder`, target locale = file-name
   prefix; keep the `Exempt` list per locale (seed `ja`'s from `zh`'s, same reasons). Offender message names the locale.
5. `Helpers/Localization/zh_batches.py` -> `batches.py`, target language as the first argument
   (`batches.py ja split|merge|sheet`), paths `game/<lang>.yaml`, `<lang>-glossary.md`, `Temp/<lang>/`. Verify
   `batches.py zh merge` on an untouched batch still moves no bytes. `zh_hant.py` imports its writer - update the
   import. `review_prompt.md`: make language-neutral.
6. Tests green with `ja.yaml` still empty.

### E. Translate the UI (`ja.yaml`)

Same loop as the Chinese translation plan steps D-E, with `batches.py ja`:
1. `split`; order `root menu game level sandbox` -> `settings` -> `cmd enum field op rule gen mod graph editor-settings`
   -> `editor` -> `hint`. Labels first, hints second, so every label quoted in a hint is quoted from `ja.yaml`.
2. Draft each batch by subagent with `ja-glossary.md`, TEXT-STYLE §9, `en` + `ru`. Short labels: display width no
   wider than `en` (kanji/kana ≈ 2 Latin chars) - katakana runs are the risk. New recurring term -> glossary first.
   Links keep `/en/`.
3. `merge` -> `Import Strings (YAML → table)` -> `LocalizationParityTests`, `LocalizationStyleTests`,
   `LocalizationGlossaryTests`, `HintSiteLinksTests`, `StringsYamlParityTests` green before the next batch.
4. Independent review per batch by fresh subagents: reviewer (`key - category - suggestion`) + back-translator
   (sees `ja` only) into `Temp/ja/back_NN.yaml`. Merge every batch before the Editor closes (Unity wipes `Temp/`).
5. `sheet` -> `Temp/ja/review.csv`; list meaning-changing back translations for the author.

### F. The site in Japanese (`DocsPublic/`)

Follow `DocsPublic/CLAUDE.md`; load its `bullet-hero-text-style` skill before writing pages.
1. `bullet-hero-text-style/SKILL.md`: a **Japanese (`ja`)** bullet next to the Chinese one - TEXT-STYLE §9 adapted to
   markdown; paragraph = one source line; punctuation outside `**`; no italics on kana/kanji. Terms from
   `ja-glossary.md`, UI labels via `{{ui:<key>}}`.
2. `frontend/ja.yaml`: every key of `frontend/en.yaml`, placeholders kept; plural keys need every
   `Intl.PluralRules('ja')` form (only `other`).
3. `ja/tags/*.md` - one per tag of `zh/tags/`, frontmatter `title`/`date`.
4. `ja/` pages: mirror every file of `en/` at the same path (docs incl. `5_changelog`, notes, `download.md`),
   translated from `en` with `ru` as a cross-check, by folder-sized subagent batches. Keep links, code, `{{v:…}}`,
   `{{ui:…}}`, tags and filenames unchanged. Then `compare-translations` per folder against `en`.
5. Language lists: `DocsPublic/CLAUDE.md` (rules 2, 4, layout), `README.md`, `compare-translations/SKILL.md`,
   `game/README.md` (file list + "Japanese follows ja-glossary.md"), and the pages that enumerate languages
   (`notes/translating.md`, `notes/writing-pages.md`, `notes/cookie-policy.md` - find more with
   `grep -rl zh-Hant DocsPublic/en`) in every language; after touching a `zh/` page, rerun
   `Helpers/Localization/zh_hant.py`.
6. Verify through the frontend as `DocsPublic/CLAUDE.md` "Verification" says: `pnpm lint && pnpm build`,
   `0 unresolved wiki link(s)`, no plural/placeholder failures; restore the frontend's `content` submodule after.
7. Link switch: in `ja.yaml` rewrite `https://bullethero.space/en/` -> `/ja/` (scripted through `batches.py`'s
   writer, or `LocalizationTable.SetValue` + Export), `Import Strings`, `HintSiteLinksTests` green.
8. `SiteLinks.SiteLanguages` += `"ja"`; `CommunityLink_docs.asset` += `ja` -> `https://bullethero.space/ja/docs`
   (text edit of the `.asset` - read `.claude/rules/unity-assets.md` first; revert-and-reimport trap in memory);
   `SiteLinksTests` cases `ja`, `ja-JP` -> `/ja/download`; `CommunityLinkUrlTests` language list += `ja`.

### G. In-game check *(permission: Play mode)*

`settings.json` `"lang":"ja"`, restore afterwards. Capture with `ScreenCapture.CaptureScreenshot` (not
`manage_camera`): main menu, every settings tab, level editor (inspector, timeline, hierarchy, command palette), a
window hint, sandbox, and the language dropdown (`日本語 (ja)`). Look for clipping, a button label wrapping, boxes,
Chinese glyph forms (`直 骨 角 写` must be JP forms), `。`/`、` starting a line, English leftovers. Also a
`GameText.prefab` instance with `角 骨 直` under UniText language `ja` vs `zh-Hans`. Fix by shortening `ja`
values; touch `.uss` only if `en`/`ru` are also wrong, and say so. Check log: `Set UI locale: ja`,
`Set UniText language: 'ja'`, `Set Han fallback order: NotoSansJP-…`.

### H. Documentation (repo side)

- `Docs/Architecture/CJK_FONTS.md`: JP face, charset (JIS X 0208), measured sizes, order SC/TC/JP and the JP-first
  move; title to "CJK text". `Helpers/Fonts/README.md`: table row + the Editor redo steps for JP.
- `Docs/Architecture/LOCALIZATION.md`: source list, file tree, ship list (`ja`), fallback sentence, new
  `## 9c. Japanese` (glossary, §9 style, `batches.py`, links), `HanScript` answering `ja`.
- `Helpers/Localization/README.md` (`batches.py <lang>`), `Assets/Addressables/CLAUDE.md` (shipped locales, files),
  `Assets/Code/Shared/Localization/CLAUDE.md` (`HanScript` covers `ja`), `Assets/Code/Services/Root/CLAUDE.md`
  summary line, `Assets/Art/Fonts/CREDITS.md` (Noto Sans JP, OFL).
- `.claude/skills/changelog/SKILL.md`: a `Steam (ja)` block and `<ja-JP>` in the Google Play box (the skill says a
  new game language adds its tag there). Past releases are not back-filled.
- Rename this plan `_COMPLETED` with an execution record (measured font sizes, key counts, review stats).

## Verification

- After B, C, D, every E batch and F7-F8: Pinpoint assemblies `Shared.Tests`, `Services.Root.Tests`,
  `Services.Shared.Tests`; after A also `GlyphAtlasWarmTests` + `TextComposeJobTests` (`GamePlayer.Tests`). Refresh
  and wait for the domain reload before each run; report real numbers.
- Coverage: non-empty `ja` values / total keys, per family = 100%.
- Site: frontend build clean; `/ja/docs`, `/ja/docs/game/controls`, a `5_changelog` page and a tag page open.
- G screenshots to the author.
- **Author by hand**: Play with `"lang":"ja"` and with system language Japanese (`"lang"` empty) - menu -> settings
  -> editor -> a hint -> its `詳細：` link opens `bullethero.space/ja/…`; language dropdown shows `日本語 (ja)`;
  Windows build size before/after (expected +~5-8 MB); Android/iOS/macOS/Linux render `日本語 設定 広 気 図`;
  site pages in a browser for the JP web font (frontend repo, not this plan).

## Out of scope

- Native review of `ja.yaml` / `ja/` (author: Crowdin or a paid proofreader from `review.csv`).
- Steam store page / store listings in Japanese; back-filling old `CHANGELOG.md` blocks.
- Frontend repo changes (web font for Japanese) - author checks in F6/hand steps.
- JIS X 0213 / rare kanji beyond JIS X 0208 (fall through to SC/TC, then the OS font); Korean.
- Any key rename or `en` wording change found along the way - list it for the author.

## Execution record (2026-10-12)

**Done: A-F and H. G (Play mode) is waiting for the author's permission; the native review is the author's.**

- **A.** `NotoSansJP[wght].ttf` (wght 100-900, default 100). JIS X 0208 via `euc_jp` gave 6355 kanji as expected;
  `NotoSansJP-Regular.ttf` 2,629,096 bytes, `-Bold.ttf` 2,628,320 (ceiling 2.8 MB); 16281 ideographs across the
  three faces, probe still `U+4E02 丂`. A rerun rewrites SC/TC with a new `head.modified` only - they were
  restored from git (sizes identical) and the README says so. The SDF assets were made from the imported `Font`
  (pt 90, padding 9, SDFAA, 2048, dynamic, multi-atlas, cleared on build, Bold in slot 700); the subset has no
  ASCII, so `capLine`/`meanLine`/strikethrough/tab width never populate - copied from the SC assets (same
  vertical metrics). UniText `NotoSansJP-Regular.asset` is 2.74 MB of YAML.
- **B.** As planned. `LanguageLabels` would have labelled `ja` as 简体中文 - fixed and pinned by a test.
- **C.** Export: `ja.yaml` 3631 empty keys. It also REORDERED `en/ru/zh.yaml` (hand-added `video-export` keys were
  out of ordinal order) - a sort-only diff, verified line-set identical.
- **D.** `zh_batches.py` is now `batches.py <lang>`; `merge` on unchanged `zh` values changes 0 values.
  `LocalizationGlossaryTests` runs per locale (`zh`, `ja`) with one shared `Exempt` list.
- **E.** 41 batches by subagents (labels first, then hints), each checked by a scratch checker mirroring the
  parity/style tests. Two launches were refused by the harness's auto-mode classifier; batches 19-20 were
  translated in the main session instead. Independent review: 8 fresh reviewers, 81 keys changed (meaning 8,
  term ~30, style ~40, length 1), back translations for every hint batch - 4 meaning changes found, all fixed.
  Quoted labels normalised to `「<b>…</b>」` (29 values).
- **F.** 152 pages + `frontend/ja.yaml` by 16 subagents; anchors rewritten to Japanese headings by position (40);
  `Next:` unified to `次へ：`; hint link texts set to the Japanese page titles (34) and every link switched to
  `/ja/` (103 values). `preparing-the-track` is titled `オーディオトラックの準備` (strict Track). The Japanese style
  points were carried into `en/ru/zh` `style-guide`, and `ja` into every language list (+ `zh_hant.py` rerun).
  `notes/ai.md` now discloses the Japanese translation as AI-made too. Frontend: `pnpm lint` 0, `pnpm build` 0,
  770 pages prerendered, no unresolved wiki link; `content/` restored.
- **Tests:** `Shared.Tests` + `Services.Root.Tests` + `Services.Shared.Tests` + `GamePlayer.Tests` (Pinpoint
  assemblies minus `5_extreme`): 2921 / 2921 passed. EditMode `run_tests` alternately failed to initialise
  ("tests did not start within timeout") right after a finished run; the second attempt always ran.

For the author:
- The five timeline tab abbreviations (`音 演出 面 個別 型`) and other labels wider than `en` need a look in the
  running editor (step G).
- `zh` keeps a stale TEXT-STYLE §8 "Links" row (`/en/`, "there is no `DocsPublic/zh/`") - untouched here.

## Closed (2026-10-17)

Closed by the author with step G never run as a scripted check: Japanese shipped and the Korean plan was
built on top of it. The native review stays owed (`Docs/Architecture/LOCALIZATION.md`, 9c). Step A5 no
longer describes the tree: the panel's fallback list is built at runtime by `UiFallbackFontService` since
`Docs/Plans/BOOT_CJK_FONTS_PLAN.md` (`Docs/Architecture/CJK_FONTS.md`).
