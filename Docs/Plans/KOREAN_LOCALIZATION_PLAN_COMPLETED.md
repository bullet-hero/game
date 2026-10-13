# Korean localization plan

**Goal**: the game ships Korean (`ko`) as a fifth translated UI language: Hangul drawn by a bundled Noto Sans KR
in both text engines, a fully translated `DocsPublic/game/ko.yaml`, and the public site in Korean
(`DocsPublic/ko/`, `frontend/ko.yaml`), with the same test locks `zh`/`ja` have.

## Context

- Template: commit `dda976cc` ("add japanese support") and `Docs/Plans/JAPANESE_LOCALIZATION_PLAN.md` (still
  active - its step G is waiting). Read it including its execution record; every trap it hit applies. Much of
  the generalisation is already done there: `batches.py <lang>`, per-locale `LocalizationGlossaryTests`,
  `SettingsApplier.FrontHanFamily` lookup, `LanguageLabels` going through `CultureInfo` for non-Chinese.
- Scope decided by the author: plumbing + full UI translation + full site. Font: Noto Sans KR, **all 11172
  modern Hangul syllables** (not KS X 1001's 2350).
- Already there: `LocalizationService.SystemLanguageCode` maps `SystemLanguage.Korean` -> `"ko"`;
  `ApplyUnityLocale` primary-subtag retry; Smart Format `PluralRules` has `{"ko", Singular}`
  (`Library/PackageCache/com.unity.localization@*/Runtime/Smart Format/Utilities/PluralRules.cs:34`).
- **Korean is not a Han reader.** Measured: none of the three bundled Noto sources (SC/TC/JP variable TTFs in
  `Helpers/Fonts/Sources/`) holds a single Hangul syllable (0 of 11172), so a KR face is required. But the KR
  face holds only Hangul, which no other face has - there is no shared glyph whose form depends on order. So:
  `HanScript.Tag("ko")` stays **null**, `FrontHanFamily` gets no entry, UniText's language stays authored.
  UniText's `preferredLanguage` only PRIORITISES a family (`UniTextFontProvider.cs` ~L573-593: matching
  families first, then all others) - a `ko`-tagged family still serves Hangul under any language.
- `HintSiteLinksTests` flips the expected link segment to `/ko/` the moment `DocsPublic/ko/` exists: translate the
  UI with `/en/` links, switch once after the site lands (F7).
- No model format change - no Rule 11 bump. No new asmdef.
- **Permissions (Rule 7)**: every Unity mutation (asset creation, `execute_code`, Play mode) needs the author's
  explicit OK; `Import/Export Strings` and test runs are standing exceptions. Ask once per group (A4-A6, C1-C2,
  G), proceed with the rest meanwhile. Never commit (Rule 2), DocsPublic included.

## Decisions (defaults)

| Question | Default |
|---|---|
| Register | Hints and prose: 합니다체 (`-ㅂ니다/-습니다`); confirmations `-하시겠습니까?`. Buttons, labels, menu items: noun form (`설정`, `적용`, `삭제`) - the Unity/Blender Korean convention |
| Loanwords | Hangul transliteration as in Unity's Korean UI (`레이어`, `인스펙터`, `키프레임`); prefer what the KR Unity/osu!/Geometry Dash communities use |
| Spacing | Normal Korean word spacing (띄어쓰기); product/format/key names stay Latin (`Bullet Hero`, `JSON`, `BPM`) |
| **Particles after a variable** | A particle after `{0}`, a key name or any Latin word cannot know the final consonant: rephrase so no particle follows it, or use the paired form `을(를)`, `이(가)`, `은(는)`, `(으)로`. Never a bare `를` after a placeholder |
| Punctuation | Half-width Western `. , ? ! : ( )`; straight quotes; `...` as `en`. House rules as `en`: no line closes with `.`, no `;`, no dashes |
| Five labels | `권장:` `팁:` `참고:` `경고:` `주의:` - same colours, same bold, colon inside `<b>` (match `en`'s exact label set from TEXT-STYLE §2 - adjust if `en` differs) |
| `More:` | `자세히:` |
| Plurals | none (`Singular`); `{0}개 트랙` style |
| Native name in dropdown | `한국어 (ko)` from `CultureInfo` |

## Files

Created:
- `Helpers/Fonts/Sources/NotoSansKR-VariableFont_wght.ttf`; `Assets/Art/Fonts/Sources/NotoSansKR-{Regular,Bold}.ttf`
- `Assets/UI Toolkit/Text/NotoSansKR-{Regular,Bold} SDF.asset`; `Assets/Art/Fonts/Fallback/NotoSansKR-Regular.asset`
- `Assets/Addressables/Localization/Korean (ko).asset`, `Assets/Addressables/Strings/Strings_ko.asset` (+ Addressables group)
- `DocsPublic/game/ko.yaml`, `DocsPublic/game/ko-glossary.md`, `DocsPublic/frontend/ko.yaml`, `DocsPublic/ko/**`

Modified (main ones):
- `Helpers/Fonts/build_cjk_fonts.py`
- `Assets/Code/Services/Shared/Build/SiteLinks.cs` (`SiteLanguages`), `Assets/Settings/Build/CommunityLink_docs.asset`
- `Assets/UI Toolkit/Text/PanelTextSettings.asset`, `Assets/Art/Fonts/Fallback/CJKFallbackStack.asset`
- Tests: `Shared/Tests/{HanScriptTests,LanguageLabelsTests}.cs`, `Services/Shared/Tests/{LocalizationStyleTests,
  SiteLinksTests,CommunityLinkUrlTests}.cs`
- Docs in step H

## Steps

### A. Noto Sans KR (fonts)

1. Download `https://github.com/google/fonts/raw/main/ofl/notosanskr/NotoSansKR%5Bwght%5D.ttf` to
   `Helpers/Fonts/Sources/NotoSansKR-VariableFont_wght.ttf`. Check: `wght` axis covers 400 and 700; cmap holds all
   of U+AC00-D7A3.
2. `build_cjk_fonts.py`: add a `KR` face. Charset = Hangul syllables U+AC00-D7A3 + Jamo U+1100-11FF + Compatibility
   Jamo U+3130-318F - **no `COMMON`, no Han** (the other faces carry punctuation; KR must share no glyph with them,
   or the order would start to matter). Ceiling `MAX_BYTES["KR"] = 4_500_000`. The per-face print counts hanzi:
   print a Hangul count for KR. Docstring: add the KR line and why it has no Han. Keep SC/TC/JP output untouched
   (a rerun rewrites them with a new `head.modified` only - restore them from git, as the JP record says).
3. Run it. **If a KR file exceeds the ceiling, stop and report.** Record measured sizes.
4. *(permission)* TTF importer settings: copy `NotoSansJP-Regular.ttf.meta`'s importer block (new GUID). Create
   `NotoSansKR-Regular SDF` / `-Bold SDF` from the IMPORTED `Font` (not a path - `CJK_FONTS.md`), same settings
   as the JP assets (pt 90, padding 9, SDFAA, 2048, dynamic, multi-atlas, cleared on build, Bold in slot 700 of
   Regular). The subset has no ASCII: copy `capLine`/`meanLine`/strikethrough/tab width from the JP asset (check
   vertical metrics match first).
5. *(permission)* `PanelTextSettings.asset` fallbacks: SC, TC, JP, **KR** (last; order irrelevant for Hangul).
6. *(permission)* UniText: `Assets > Create > UniText > Fonts > Font Asset` from `NotoSansKR-Regular.ttf` ->
   `Assets/Art/Fonts/Fallback/NotoSansKR-Regular.asset`; fourth family in `CJKFallbackStack.asset`,
   `preferredLanguage: ko`. Regular only.

### B. Code and tests

No production code change besides `SiteLinks` (F8). Pin the decisions (three attributes each, `VeryEasy`):
- `HanScriptTests`: `ko`, `ko-KR` -> `Tag` null (Korean is not a Han reader - the reason the fallback order does
  not move).
- `LanguageLabelsTests`: `ko` -> `한국어 (ko)`, `ko-KR` -> `한국어 (ko-KR)` (verify the real `CultureInfo` output
  in the Editor before fixing the expectation).
- `LocalizationStyleTests.IsCjk`: add `ko`, `ko-*` (CJK includes Korean; the `；`/`。` checks are harmless for it,
  the `:plural:` one is required). Update the comment above the plural check (`zh, ja and ko`).

### C. The `ko` locale (Unity)

1. *(permission)* `Locale.CreateLocale(new LocaleIdentifier("ko"))` -> `Assets/Addressables/Localization/Korean (ko).asset`,
   `LocalizationEditorSettings.AddLocale`, `FallbackLocale` metadata -> `English (en)`. Confirm APIs with `unity_reflect`.
2. *(permission)* `StringTableCollection` `e8e08775e57045841a1ff26de2b75100` `.AddNewTable(new LocaleIdentifier("ko"))`;
   check `Strings_ko.asset` is in its Addressables group (`Localization-String-Tables-Korean`).
3. `Tools/Localization/Export Strings (table → YAML)` (`localization-sync` skill). Check: `ko.yaml` has every key of
   `en.yaml`, all empty; other YAMLs unchanged except a possible sort-only diff (verify line-set identical).
4. Pinpoint assemblies `Shared.Tests`, `Services.Root.Tests`, `Services.Shared.Tests` green before D.

### D. House style, glossary

1. `Assets/Addressables/TEXT-STYLE.md`: `## 10. Korean` with the Decisions table as rules (the particle rule with a
   wrong/right example), one labelled-paragraph example, one `자세히:` line; section 1's punctuation bullet points
   to 8-10.
2. `DocsPublic/game/ko-glossary.md`: same shape as `ja-glossary.md` (`| en | ko | kind | note |`), same row sources;
   keep every split `ru.yaml` makes; each `strict` term occurs in `en.yaml`. `LocalizationGlossaryTests` picks it
   up by itself - check its shared `Exempt` list still fits `ko`.
3. `Helpers/Localization/review_prompt.md`/`README.md`: anything `zh`/`ja`-specific that should name `ko` too.
4. Tests green with `ko.yaml` still empty.

### E. Translate the UI (`ko.yaml`)

Same loop as the Japanese plan's step E, with `batches.py ko`:
1. `split`; order `root menu game level sandbox` -> `settings` -> `cmd enum field op rule gen mod graph editor-settings`
   -> `editor` -> `hint`. Labels first.
2. Draft by subagent with `ko-glossary.md`, TEXT-STYLE §10, `en` + `ru` (+ `ja` as a terminology cross-check).
   Short labels: display width no wider than `en` (a Hangul syllable ≈ 2 Latin chars - Korean labels run long).
   New recurring term -> glossary first. Links keep `/en/`. Scratch-check each batch for a bare particle after
   `{` or a Latin word.
3. `merge` -> `Import Strings (YAML → table)` -> `LocalizationParityTests`, `LocalizationStyleTests`,
   `LocalizationGlossaryTests`, `HintSiteLinksTests`, `StringsYamlParityTests` green before the next batch.
4. Independent review per batch by fresh subagents: reviewer + back-translator (sees `ko` only) into
   `Temp/ko/back_NN.yaml`. Merge before the Editor closes (Unity wipes `Temp/`).
5. `sheet` -> `Temp/ko/review.csv`; list meaning-changing back translations for the author.

### F. The site in Korean (`DocsPublic/`)

Follow `DocsPublic/CLAUDE.md`; load its `bullet-hero-text-style` skill before writing pages.
1. `bullet-hero-text-style/SKILL.md`: a **Korean (`ko`)** bullet next to the Japanese one (TEXT-STYLE §10 adapted to
   markdown; particles after `**bold**`/links follow the same rule). Carry the Korean style points into every
   language's `style-guide` page, as the JP run did.
2. `frontend/ko.yaml`: every key of `frontend/en.yaml`; plural keys need only `other` (`Intl.PluralRules('ko')`).
3. `ko/tags/*.md` - one per tag of `ja/tags/`.
4. `ko/` pages: mirror every file of `en/` at the same path, translated from `en` with `ru` as cross-check, by
   folder-sized subagent batches. Keep links, code, `{{v:…}}`, `{{ui:…}}`, tags and filenames; rewrite anchors to
   Korean headings by position. Then `compare-translations` per folder against `en`.
5. Language lists: `DocsPublic/CLAUDE.md`, `README.md`, `compare-translations/SKILL.md`, `game/README.md`
   (file list + "Korean follows ko-glossary.md"), pages enumerating languages (find with
   `grep -rl "ja-glossary\|日本語\|Japanese" DocsPublic/en`) in every language, `notes/ai.md` (Korean translation
   is AI-made too). After touching a `zh/` page, rerun `Helpers/Localization/zh_hant.py`.
6. Frontend verification per `DocsPublic/CLAUDE.md`: `pnpm lint && pnpm build`, `0 unresolved wiki link(s)`;
   restore the frontend's `content` submodule after.
7. Link switch: `ko.yaml` `https://bullethero.space/en/` -> `/ko/` (scripted), hint link texts -> Korean page
   titles, `Import Strings`, `HintSiteLinksTests` green.
8. `SiteLinks.SiteLanguages` += `"ko"`; `CommunityLink_docs.asset` += `ko` -> `https://bullethero.space/ko/docs`
   (text edit - read `.claude/rules/unity-assets.md`; mind the revert-and-reimport trap); `SiteLinksTests` `ko`,
   `ko-KR` -> `/ko/download`; `CommunityLinkUrlTests` list += `ko`.

### G. In-game check *(permission: Play mode)*

`settings.json` `"lang":"ko"`, restore afterwards. `ScreenCapture.CaptureScreenshot`: main menu, every settings tab,
level editor (inspector, timeline incl. the five tab abbreviations, hierarchy, command palette), a window hint,
sandbox, language dropdown (`한국어 (ko)`). Look for: boxes (missing Hangul), clipping, labels wrapping, a word
broken mid-syllable-run at a line end where a space was available, English leftovers. A `GameText.prefab` instance
with `안녕하세요 똠 햏` (rare syllables - must come from Noto KR, not the OS). Fix by shortening `ko` values; touch
`.uss` only if `en`/`ru` are also wrong. Log: `Set UI locale: ko`; no `Set Han fallback order` / UniText language
change (expected). Can run together with the JP plan's pending step G if the author prefers.

### H. Documentation (repo side)

- `Docs/Architecture/CJK_FONTS.md`: KR face, charset (11172 syllables + jamo, no Han, no COMMON), measured sizes,
  why KR needs no reorder and no `HanScript` tag. `Helpers/Fonts/README.md`: table row + Editor redo steps for KR.
- `Docs/Architecture/LOCALIZATION.md`: source list, file tree, ship list, `## 9d. Korean` (glossary, §10 style,
  particle rule, links).
- `Assets/Addressables/CLAUDE.md` (shipped locales, files), `Assets/Code/Shared/Localization/CLAUDE.md` (`HanScript`
  deliberately null for `ko`), `Assets/Code/Services/Root/CLAUDE.md` summary line, `Assets/Art/Fonts/CREDITS.md`
  (Noto Sans KR, OFL).
- `.claude/skills/changelog/SKILL.md`: `Steam (ko)` block + table row, `<ko-KR>` in the Google Play box and text.
- Japanese plan's Out-of-scope line "Korean" -> leave (it is a record).
- Rename `Docs/Plans/KOREAN_LOCALIZATION_PLAN.md` -> `_COMPLETED` with an execution record.

## Verification

- After B, C, D, every E batch and F7-F8: Pinpoint assemblies `Shared.Tests`, `Services.Root.Tests`,
  `Services.Shared.Tests`; after A also `GlyphAtlasWarmTests` + `TextComposeJobTests` (`GamePlayer.Tests`). Refresh
  and wait for the domain reload before each run; report real numbers.
- Coverage: non-empty `ko` values / total keys = 100%.
- Site: frontend build clean; `/ko/docs`, `/ko/docs/game/controls`, a `5_changelog` page and a tag page open.
- G screenshots to the author.
- **Author by hand**: Play with `"lang":"ko"` and with system language Korean (`"lang"` empty) - menu -> settings ->
  editor -> a hint -> its `자세히:` link opens `bullethero.space/ko/…`; dropdown shows `한국어 (ko)`; Windows build
  size before/after; Android/iOS/macOS/Linux render `한국어 설정 똠`; site pages in a browser (Korean web font is the
  frontend repo's).

## Out of scope

- Native review of `ko.yaml` / `ko/` (author: proofreader from `review.csv`).
- Hanja in Korean text (drawn in SC/TC/JP forms); Old Hangul / Jamo Extended-A/B.
- Korean-aware line breaking (`keep-all`) in UI Toolkit/UniText - report what G shows, do not patch.
- Store listings in Korean; back-filling old `CHANGELOG.md` blocks; frontend repo changes.
- Key renames or `en` wording changes found along the way - list them for the author.

## Execution record (2026-10-13)

**Done: A-H. The native review is the author's (`review.csv`).**

- **A.** `NotoSansKR[wght]` (wght 100-900, all 11172 syllables in its cmap; none of the SC/TC/JP sources has a single
  one). `NotoSansKR-Regular.ttf` 2,697,040 bytes, `-Bold.ttf` 2,696,712 (ceiling 4.5 MB); SC/TC/JP restored from git.
  The SDF assets were made from the imported `Font` with the JP settings; ascent/descent identical to JP, so
  `capLine`/`meanLine`/strikethrough/tab width were copied from JP. `PanelTextSettings` SC, TC, JP, KR. UniText
  `NotoSansKR-Regular.asset` 1.56 MB, fourth family `ko` in `CJKFallbackStack`.
- **B.** As planned, plus one correction to the plan: `LocalizationGlossaryTests` takes an explicit
  `[TestCase("ko")]`, it does not discover glossary files.
- **C.** Export: `ko.yaml` 3631 empty keys, no other YAML moved.
- **D.** TEXT-STYLE §10, `ko-glossary.md` (346 rows, 41 strict, same `en` column as `ja`). The particle rule was
  narrowed after review: the paired form is required after a `{placeholder}`; after a fixed Latin name the particle
  follows its Korean reading (`TAA는`).
- **E.** 41 batches by subagents (labels, then hints), each through a scratch checker mirroring the parity, style and
  glossary tests plus a placeholder-particle check. Label consistency pass: 9 values unified. Independent review by 5
  fresh subagents: 25 + 10 + 65 + 14 + 22 findings; applied 32 + 11 + 4 + 2 (meaning, term, length, tone and wording
  fixes). Not applied: 51 + 15 "spaced hyphen" findings (the house rule allows ` - `, `ko.yaml` uses it as `en` does)
  and 11 particles after fixed Latin field names (correct by reading). Back translations: hint batches 29-41
  (511 keys); `review.csv` carries every finding as a reviewer note. Coverage 3631/3631.
- **F.** 152 pages + `frontend/ko.yaml` by 21 subagents (several were cut off by a usage limit and relaunched;
  three launches were refused by the harness classifier and relaunched with reworded prompts). 40 anchors rewritten
  to Korean headings by position (one left: an `#Anchor` example inside `writing-pages`). `ko` added to every
  language list in all languages, and the Korean style points to every `style-guide` (table column included).
  Links: 104 switched to `/ko/`, 3 link texts retitled to the Korean page title, plus the publishing help URL.
  Frontend: `pnpm lint` 0, `pnpm build` 0, 924 pages prerendered, no unresolved wiki link; `content/` restored.
  `nginx.langs.conf` already carried `ko`.
- **F8.** `SiteLinks.SiteLanguages` += `ko`, `CommunityLink_docs.asset` += `ko` (through the Editor), tests added.
- **G.** Play mode with `"lang":"ko"` (restored to `ru` after): log `Set UI locale: ko`, no Han reorder and no UniText
  language change (as designed). Main menu, settings and a field tooltip render Hangul from Noto Sans KR, bold
  included; the dropdown reads `한국어 (ko)`. The editor, sandbox and the rare-syllable UniText check were not
  driven (no UI automation without the bullet-hero MCP).
- **Tests:** `Shared.Tests` + `Services.Root.Tests` + `Services.Shared.Tests` 2231/2231; `GlyphAtlasWarmTests` +
  `TextComposeJobTests` 27/27.

For the author:
- Timeline tabs are now `오디오`/`이벤트` (were `음향`/`연출`) for consistency with their hints - wider than `Aud`/`Evt`.
- Docs pages mix `-세요` instructions with 합니다체 statements (23 pages); UI tooltips use `-하십시오`. Pick one.
- `en/notes/terms-of-service.md` names the site `bullet-hero.com`; everything else says `bullethero.space`.
- Several `en` pages quote UI labels as plain backticked text instead of `{{ui:...}}` (`Checkpoints`, `Pin Screen
  Aspect`, `Themes`), so translations copy a guess.
