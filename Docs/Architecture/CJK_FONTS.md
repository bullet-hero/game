# CJK text: the fallback fonts

Split out of `Assets/Code/Services/Root/CLAUDE.md`, which keeps the summary and links here.

How the two text engines - UI Toolkit for the interface, UniText for level text - draw Chinese,
Japanese and Korean. The font files themselves, their character sets and how to rebuild them: `Helpers/Fonts/README.md`.

## The interface: `PanelTextSettings.asset`

`Assets/UI Toolkit/Text/PanelTextSettings.asset` is **the panel's only source of CJK glyphs.** The
UI's one face is JetBrains Mono (`:root` in `Style.uss`), which has none; the global fallback list
holds dynamic `NotoSansSC-Regular SDF`, `NotoSansTC-Regular SDF`, `NotoSansJP-Regular SDF` and
`NotoSansKR-Regular SDF`, each
with its `-Bold SDF` in weight slot 700, so a missing glyph is taken from Noto before UI Toolkit's last-resort OS fallback is
ever reached.

- **That order also decides the Han-unification form of every ideograph the fonts share**:
  Simplified wins, and `SettingsApplier` moves the reader's face to the front - TC for a Traditional
  reader, JP for a Japanese one (`HanScript.Tag`) - restoring the authored order in `Dispose`. JP is
  authored LAST of the three so a Chinese reader never gets Japanese forms.
- **KR is last and never moves.** It holds Hangul and nothing else - no Han, no punctuation - so it
  shares no codepoint with the other faces and the order never decides a Korean glyph.
  `HanScript.Tag` is null for `ko` on purpose: a Korean reader writes no Han in this game's text.
- **A fallback `FontAsset` must be built from an IMPORTED `Font`** - one made from a file path
  (`CreateFontAsset(string path, ...)`) is not drawn at all under the Advanced Text Generator, not even
  its Latin. Measured in Play mode, Unity 6000.6.0f1, 2026-09-28.

## Every build carries Chinese, Japanese and Korean, cut to the common set of each script

No per-region build, no language pack. `Helpers/Fonts/build_cjk_fonts.py` makes the eight TTFs from
Google's variable originals (kept in `Helpers/Fonts/Sources/`): SC = GB2312, 6763 hanzi, 2.45 MB per
face; TC = every Big5 hanzi, 13051, 5.05 MB per face; JP = JIS X 0208 kanji, 6355, 2.63 MB per face; KR = every modern Hangul syllable (11172) and the
jamo, 2.70 MB per face. Chinese alone was 15 MB for its four instead of 35.5; Japanese adds 5.3 MB,
Korean 5.4 MB.

- **The faces need not each hold the union** - all sit in the chain, so one covers another
  (16281 ideographs together). Kana is in SC, TC and JP; JP exists for the Japanese FORMS of shared
  ideographs and for shinjitai (広 気 図) neither Chinese set holds - and anything rarer is drawn by the OS font, which ends the chain of both
  text engines (the script's PROBE, `U+4E02 丂`, is the check).
- **KR is not cut to KS X 1001's 2350 syllables**: a level author types any modern syllable, and one
  drawn by the OS font in the middle of a Hangul word reads as a different typeface. Measured: none
  of Google's SC/TC/JP variable files holds a single Hangul syllable, so KR is the only source.
- **The weights are STATIC instances** (`wght` 400 and 700): the variable files default to 100, and UI
  Toolkit draws a variable font at its default, so the ideographs came out hairline next to JetBrains
  Mono's 400.
- Rerunning the script is `Helpers/Fonts/README.md`.

## Level text takes the same fonts a second time, Regular only

UniText does not read a TTF: a `UniTextFont` embeds its own zstd copy, so
`Assets/Art/Fonts/Fallback/NotoSans{SC,TC,JP,KR}-Regular.asset` ship more again (SC and TC about 3.8 MB,
JP 2.7 MB, KR 1.6 MB as asset YAML - Hangul compresses well), and bold level text
is UniText's synthetic bold rather than another copy.

- They form `CJKFallbackStack.asset` (SC family tagged `zh-Hans`, TC `zh-Hant`, JP `ja`, KR `ko`), which is
  `GameText.prefab`'s `fontStack` - the fallback under every preset and every font a level brings,
  since `TextsProvider` only ever sets `.Font`. `GamePlayer`'s `TextCharacterCache` copies the stack
  onto its warm slots.
- **The Han choice there is not a reorder but `UniTextSettings.Language`**, which `SettingsApplier`
  sets to `zh-Hans`/`zh-Hant`/`ja` for a Chinese or Japanese reader (`HanScript.Tag`) and hands back
  as authored for everyone else - a Korean reader included - and on `Dispose`. A `ko`-tagged family is
  only PREFERRED under a `ko` language; UniText still falls through to it for Hangul under any other.
