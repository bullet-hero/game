# Chinese localization plan

**Goal**: every build, whatever store or region it ships to, can show Chinese — UI and level text, Simplified and
Traditional — with the CJK fonts cut to what "Chinese in general" needs, and a `zh` UI locale that translators can
start filling.

## Context

- Locale codes (fixed by the author): `zh` = Simplified, `zh-Hant` = Traditional. `LocalizationService.SystemLanguageCode`
  already maps devices to `zh-Hans`/`zh-Hant`, and `SettingsApplier.ApplyUnityLocale` retries with the primary subtag,
  so a `zh-Hans` device finds a shipped `zh`.
- Already landed (uncommitted work of the same session): Noto Sans SC/TC as UI Toolkit fallbacks —
  `Assets/Art/Fonts/Sources/NotoSans{SC,TC}-{Regular,Bold}.ttf` (static instances, wght 400/700, cut from Google's
  variable files with `fontTools.varLib.instancer`), `Assets/UI Toolkit/Text/NotoSans{SC,TC}-{Regular,Bold} SDF.asset`
  (dynamic, Bold in weight slot 700 of its Regular), `Assets/UI Toolkit/Text/PanelTextSettings.asset` (fallbacks SC,
  then TC), referenced from `PanelSettings.asset`. `SettingsApplier.ApplyHanFallbackOrder` puts TC first for a
  Traditional reader (`IsTraditionalChinese`, tested by `Services.Root.Tests/HanFallbackOrderTests`).
- **Constraint from the author**: repository size does not matter; BUILD size must shrink; every build stays
  language-universal (no per-region builds, no downloadable language packs). The design that follows: bundle the
  COMMON set of each script, and let the OS font cover the long tail — both text engines already end their fallback
  chain in the OS (UI Toolkit: "Dynamic OS fallback"; UniText: `SystemFont.Default`, `systemFontDisabled: 0`).
- Today the four TTFs are 35.5 MB and ship whole (`Game.unity` → `RootScope._panelSettings` → `PanelSettings` →
  `PanelTextSettings` → SDF assets → TTFs, `includeFontData: 1`).
- **A UniText font embeds its own zstd copy of the font bytes** (`UniTextFontPayload`, published to
  `StreamingAssets/UniText/Fonts` by `UniTextEmbeddedFontBuildProcessor`). Anything given to UniText ships a SECOND
  time. So level text gets the Regular faces only, and only after they are subset.
- Level text resolves fonts through `TextsProvider.SetFont` (only `.Font` is set); `GameText.prefab` has
  `fontStack: {fileID: 0}`, so a stack assigned there is the fallback under EVERY preset and every level font.
  `UniTextFontStack.FontFamily.preferredLanguage` + `UniTextSettings.Language` (project-wide BCP 47 tag) choose
  between SC and TC forms — the UniText counterpart of the UI Toolkit reorder.
- Unity Localization today: `m_UseFallback: 0`, no Fallback Locale metadata. An untranslated `zh` key would show
  "No translation found…". The language dropdown (`SettingsValues.BuildLanguageChoices`) is built from
  `AvailableLocales` and shows raw codes by design.

### Measured subset sizes (Regular face; bold is the same within ±1%)

| Face | Character set | Size |
|---|---|---|
| SC | GB2312, 6763 hanzi + common CJK blocks | 2.44 MB |
| TC | all Big5 hanzi, 13051 + common CJK blocks | 5.04 MB |
| (not chosen) SC | GB2312 ∪ Big5 | 5.73 MB |

Faces do not each need the union: a character missing from TC is found in SC and vice versa, since both are in the
chain. Union coverage is 15431 hanzi. Expected UI font total ≈ 15 MB (was 35.5), plus ≈ 5–6 MB zstd for UniText.

## Files

Created:
- `Helpers/Fonts/build_cjk_fonts.py`, `Helpers/Fonts/README.md`
- `Helpers/Fonts/Sources/NotoSans{SC,TC}-VariableFont_wght.ttf` (Google originals, LFS by the `*.ttf` rule)
- `Assets/Art/Fonts/Fallback/NotoSans{SC,TC}-Regular.asset` (UniText fonts), `Assets/Art/Fonts/Fallback/CJKFallbackStack.asset`
- `Assets/Addressables/Localization/Chinese (zh).asset`, `Assets/Addressables/Strings/Strings_zh.asset`
- `DocsPublic/game/zh.yaml`
- `Assets/Code/Services/Shared/Tests/LocalizationParityTests.cs`

Modified:
- `Assets/Art/Fonts/Sources/NotoSans{SC,TC}-{Regular,Bold}.ttf` (overwritten in place — GUIDs stay)
- `Assets/UI Toolkit/Text/NotoSans*-* SDF.asset` (dynamic data cleared)
- `Assets/Art/Fonts/GameText.prefab` (`fontStack`)
- `Assets/Code/GamePlayer/Providers/TextCharacterCache.cs` (`CreateSlot` copies `FontStack`)
- `Assets/Code/Services/Root/Services/SettingsApplier.cs`, `Assets/Code/Services/Root/Tests/HanFallbackOrderTests.cs`
- `Assets/Addressables/Localization/Localization Settings.asset` (string database `UseFallback`)
- `Assets/Code/Services/Shared/Tests/HintSiteLinksTests.cs`
- `Assets/Code/Services/Root/CLAUDE.md`, `Assets/Addressables/CLAUDE.md`, `DocsPublic/game/README.md`

## Steps

### A. Subset the CJK fonts (build size)

1. Download the originals into `Helpers/Fonts/Sources/`:
   `https://github.com/google/fonts/raw/main/ofl/notosanssc/NotoSansSC%5Bwght%5D.ttf` and
   `https://github.com/google/fonts/raw/main/ofl/notosanstc/NotoSansTC%5Bwght%5D.ttf`, saved as
   `NotoSans{SC,TC}-VariableFont_wght.ttf`. Check: `fontTools` reports a `wght` axis 100–900, default 100.
2. Write `Helpers/Fonts/build_cjk_fonts.py` (Python 3 + `fontTools`, stdlib only otherwise, no network):
   - `instancer.instantiateVariableFont` at `wght=400` and `700`, `updateFontNames=True`.
   - Character sets built from stdlib codecs, not from a downloaded list:
     - `COMMON` = U+2000–206F, U+3000–303F, U+3040–30FF, U+3100–312F, U+31A0–31BF, U+FE10–FE1F, U+FE30–FE4F,
       U+FF00–FFEF.
     - SC = every char decoding from GB2312 rows lead 0xB0–0xF7 × trail 0xA1–0xFE, plus `COMMON`.
     - TC = every char decoding from Big5 lead 0xA4–0xF9 × trail 0x40–0x7E, 0xA1–0xFE that lies in U+4E00–9FFF,
       plus `COMMON`.
   - `fontTools.subset` with `layout_features=['*']` (keeps `locl`, `vert`), `name_IDs=['*']`, `notdef_outline=True`,
     `hinting=False` (SDF rendering does not use hinting).
   - Write to `Assets/Art/Fonts/Sources/NotoSans{SC,TC}-{Regular,Bold}.ttf`, overwriting (keeps the `.meta` GUIDs the
     SDF assets reference).
   - Print per output: hanzi count, file size, and a PROBE — the first code point in U+4E00–9FFF covered by neither set
     (the OS-fallback test character used in step A5).
3. Run it. Expected: SC files ≤ 2.5 MB each, TC files ≤ 5.1 MB each (hinting off makes them smaller than the table).
   **If any file is larger than that, stop and report** — the charset code is wrong.
4. In the Editor: `refresh_unity`, then for each of the four `Assets/UI Toolkit/Text/NotoSans*-* SDF.asset` call
   `FontAsset.ClearFontAssetData(true)` and save — glyph indices change when a font is subset, so any glyph cached from
   the full file is stale. Check: `m_GlyphTable` and `m_CharacterTable` are empty in each asset's YAML.
5. Play mode, add a Label with `设置 退出遊戲 Settings 12345` plus the PROBE character (use the `__cjk_test` overlay
   approach: `UIElementsRuntimeUtility.GetSortedPlayerPanels` via reflection, add a Label, capture with
   `ScreenCapture.CaptureScreenshot` — NOT `manage_camera screenshot`, which renders the UI composite upside down).
   Expected: every ideograph drawn, the PROBE drawn too (from the OS font), no boxes.

### B. Level text (UniText)

1. Select `Assets/Art/Fonts/Sources/NotoSansSC-Regular.ttf`, `Assets > Create > UniText > Fonts > Font Asset`
   (`UniTextMenu.Create.FontAsset`, handler `UniTextFontEditor.cs:456`); move the result to
   `Assets/Art/Fonts/Fallback/NotoSansSC-Regular.asset`. Same for TC. Bold faces are NOT created — level bold uses
   UniText's synthetic bold, to keep the second copy small.
2. Create `Assets/Art/Fonts/Fallback/CJKFallbackStack.asset` (`Font Stack (Combined)` from both fonts, or a new
   `UniTextFontStack`): family 0 = SC with `preferredLanguage` `zh-Hans`, family 1 = TC with `zh-Hant`, `name` empty,
   `fallbackStack` none.
3. `Assets/Art/Fonts/GameText.prefab`: set `fontStack` to `CJKFallbackStack`. Do NOT add it to
   `GameResources._fontPresets` — it is a fallback, not a font an author picks.
4. `TextCharacterCache.CreateSlot` (`Assets/Code/GamePlayer/Providers/TextCharacterCache.cs:108-118`): copy
   `FontStack` from the prefab next to the existing `RenderMode` copy (`:72`), so warm-up rasterizes CJK into the Noto
   atlas instead of the OS font's.
5. `SettingsApplier`: add `internal static string HanLanguageTag(string code)` → `"zh-Hant"` when
   `IsTraditionalChinese(code)`, `"zh-Hans"` when the primary subtag is `zh`, otherwise `null`. In
   `ApplyHanFallbackOrder` (keep the name) capture `UniTextSettings.Language` once, then set it to
   `HanLanguageTag(_localization.Current) ?? captured`; `RestoreHanFallbackOrder` writes the captured value back.
   Log the change alongside the existing `Set Han fallback order` line.
6. `HanFallbackOrderTests`: add `[TestCase]`s for `HanLanguageTag` (`zh`→`zh-Hans`, `zh-Hans`→`zh-Hans`,
   `zh-CN`→`zh-Hans`, `zh-TW`→`zh-Hant`, `zh-Hant`→`zh-Hant`, `en`→null, `ja`→null, `""`→null, `null`→null), same three
   metadata attributes, `VeryEasy`.
7. Check: open any level with a Text object in the level editor, set its text to `设置 退出遊戲 角`; with language
   `ru` the forms are Simplified, with `zh-Hant` (edit `settings.json` `"lang"`) `角` shows the Traditional form
   (vertical stroke through the bottom).

### C. The `zh` UI locale

Use `unity_reflect` to confirm each Localization API before calling it; these are the expected ones.
1. Create the locale: `Locale.CreateLocale(new LocaleIdentifier("zh"))`, save as
   `Assets/Addressables/Localization/Chinese (zh).asset`, `LocalizationEditorSettings.AddLocale(locale)`.
2. Fallback: add `FallbackLocale` metadata on the `zh` locale pointing at `English (en)`, and set the string
   database's `UseFallback` to true in `Localization Settings.asset`. `ru` gets no metadata and is unaffected.
3. Table: `StringTableCollection` (GUID `e8e08775e57045841a1ff26de2b75100`) `.AddNewTable(new LocaleIdentifier("zh"))`.
   Check: `Assets/Addressables/Strings/Strings_zh.asset` exists and is in the Localization Addressables group.
4. Run `Tools/Localization/Export Strings (table → YAML)` (standing MCP exception). Check: `DocsPublic/game/zh.yaml`
   exists, has every key of `en.yaml`, every value `""`; `en.yaml`/`ru.yaml` unchanged in `git diff`.
5. Play mode with `"lang":"zh"`: console shows `Set UI locale: zh`, the UI reads English (fallback), no
   "No translation found" text anywhere in the main menu and settings screens; the language dropdown lists `zh`.

### D. Tests that guard translations

1. `LocalizationParityTests` (`Assets/Code/Services/Shared/Tests/`, read YAML the way `StringsYamlParityTests` does):
   for every locale other than `en`, for every key whose value is non-empty, compare with `en`:
   - the multiset of rich-text tag names (`<b>`, `</b>`, `<color=…>`, `<link=…>`, …);
   - the set of `{…}` placeholders and of `[UPPER_CASE]` placeholders;
   - `<link="…">` targets, with a `https://bullethero.space/<lang>/` segment normalized away; `hint_*` link targets
     must match exactly.
   One test per rule, `Normal`. **If `ru` already fails any rule, stop and report the failing keys** — do not edit
   `ru.yaml` to make it pass.
2. `HintSiteLinksTests`: a locale with no `DocsPublic/<code>/` folder (the site has no pages in it) must link with the
   `en` segment to an existing `DocsPublic/en/` page; a locale with a folder keeps today's rule. Empty values pass.

### E. Documentation

1. `Assets/Code/Services/Root/CLAUDE.md` (the PanelTextSettings paragraph): the subset script, the charsets, the
   measured sizes, "OS covers the tail", the UniText stack and why it carries Regular only (second zstd copy), and
   `UniTextSettings.Language` being written by `SettingsApplier`.
2. `Helpers/Fonts/README.md`: how to rerun the script, and that rerunning requires step A4 again and recreating the
   UniText fonts of step B1 (their payload is a copy made at creation).
3. `Assets/Addressables/CLAUDE.md`: "Only **en** and **ru** ship" → en, ru, zh; the file list at line 10; the key count
   at line 43 (3047); the fallback-to-en setting and that it exists for partially translated locales.
4. `DocsPublic/game/README.md`: add `zh.yaml   Chinese (Simplified)` to the file list.

## Verification

- Tests (Pinpoint assemblies, see `Docs/TESTING.md`): `Services.Root.Tests` and `Services.Shared.Tests`, plus
  `GlyphAtlasWarmTests`/`TextComposeJobTests` in `GamePlayer.Tests` for step B4. Report the real numbers.
- Steps A5, B7, C5 are Play mode checks with a captured Game view image each.
- Build size (author — builds need permission): a Windows build before and after; compare the `Bullet Hero_Data`
  folder size and the fonts in the Editor.log Build Report. Expected: fonts ≈ 20 MB total instead of ≈ 35.5 MB.
- Hand checks for the author: Linux/Steam Deck, Android, iOS, macOS — `设置 退出遊戲` plus the PROBE character render.

## Out of scope

- The translation itself: glossary and style guide, drafting `zh.yaml`, cross-model review, Crowdin, native review,
  the Steam store page. Separate track.
- `zh-Hant` locale: repeat C and D with code `zh-Hant` once its translation starts.
- Site pages in Chinese, `SiteLinks.SiteLanguages`, `CommunityLink_docs.asset` URLs.
- Bounded glyph warm-up for CJK-heavy levels (`Docs/Issues/GLYPH_WARM_ANALYSIS.md`) — only once such levels exist.
- Native language names in the dropdown (codes are shown by design).
- Forcing a panel repaint when the Han order flips; UniText bold faces; Japanese/Korean coverage beyond kana.
- No model format change: `StringLanguage.LanguageCode` is a free string — no Rule 11 bump.

## Execution record (2026-09-28)

Executed top to bottom and verified. Where the plan and the world differed:

- **A1** - the originals came from the same Google URLs, fetched earlier the same day (a fresh download
  stalled at ~12 KB/s); the axes were checked as the step asks: `wght` 100-900, default 100.
- **A3** - sizes: SC 2,446,584 / 2,447,468 bytes, TC 5,047,156 / 5,043,892 bytes, 14.98 MB for the four
  (was 35.5). PROBE `U+4E02 丂`. The script reconfigures stdout to UTF-8 - a Windows console in cp1251
  could not print the probe.
- **B1-B2** - the UniText fonts came out 2.66 MB and 5.04 MB as YAML; the payload is a hex-encoded byte
  array there, so about 3.8 MB in a build. The stack was made with the package's own
  `Font Stack (Combined)` menu and moved to `CJKFallbackStack.asset`.
- **C3** - adding the table also created the Addressables group
  `Localization-String-Tables-Chinese (Simplified)` and its three schemas.
- **C4** - the shared data held 3086 keys by then, not 3047: 39 `settings_quick-setup_*` /
  `menu_main_quick-setup-btn` keys from parallel work, already in `en.yaml`/`ru.yaml`. Export left
  `en.yaml` and `ru.yaml` byte-identical; `zh.yaml` has all 3086 keys, every value empty.
- **D1 - CHANGED WITH THE AUTHOR'S CONSENT.** `ru` failed the rules as written, deliberately: an extra
  `<b>` pair in `hint_editor_inspector_shader-type_body` and `hint_settings_game-editor_body`, and
  `vertoker.ru` for `vertoker.net` in `settings_other_made-by`. The author chose to loosen the rules:
  tags compare as the SET of kinds (balance stays `LocalizationStyleTests`' job), and only the game's
  own link targets are compared (a hint key, a `bullethero.space` page) - an external site may have a
  regional copy. `ru.yaml` was not edited.

Verification, all real numbers:
- `Services.Root.Tests` + `Services.Shared.Tests`: 1109 / 1109 passed. `GlyphAtlasWarmTests` +
  `TextComposeJobTests`: 27 / 27.
- A5: Play mode, `设置 退出遊戲 Settings 12345` plus `丂` - every ideograph drawn in Regular and Bold,
  the probe from the OS font, no boxes.
- B7: a `GameText.prefab` instance with the JetBrains Mono preset as its font - `角 骨 次 化` switch
  between Simplified and Traditional forms with `UniTextSettings.Language` `zh-Hans` / `zh-Hant`,
  i.e. the ideographs come from the Noto stack and honour `preferredLanguage`. Checked by a runtime
  instance rather than a level Text object in the editor.
- C5: `"zh"` applied at runtime - `SelectedLocale` `zh`, UniText language `zh-Hans`, 223 text elements
  in the menu with no "No translation found", the menu reads English. `AvailableLanguages` is
  `zh, en, ru` - Unity Localization orders them, so `zh` is listed first.
- After exiting Play mode `PanelTextSettings` is back to SC, TC and `UniTextSettings.asset` has no diff.
- Not done here (the author's): the Windows build before/after, and the device checks.
