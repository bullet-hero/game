# CJK text: the fallback fonts

Split out of `Assets/Code/Services/Root/CLAUDE.md`, which keeps the summary and links here.

How the two text engines - UI Toolkit for the interface, UniText for level text - draw Chinese and
Japanese. The font files themselves, their character sets and how to rebuild them: `Helpers/Fonts/README.md`.

## The interface: `PanelTextSettings.asset`

`Assets/UI Toolkit/Text/PanelTextSettings.asset` is **the panel's only source of CJK glyphs.** The
UI's one face is JetBrains Mono (`:root` in `Style.uss`), which has none; the global fallback list
holds dynamic `NotoSansSC-Regular SDF`, `NotoSansTC-Regular SDF` and `NotoSansJP-Regular SDF`, each
with its `-Bold SDF` in weight slot 700, so a missing glyph is taken from Noto before UI Toolkit's last-resort OS fallback is
ever reached.

- **That order also decides the Han-unification form of every ideograph the fonts share**:
  Simplified wins, and `SettingsApplier` moves the reader's face to the front - TC for a Traditional
  reader, JP for a Japanese one (`HanScript.Tag`) - restoring the authored order in `Dispose`. JP is
  authored LAST so a Chinese reader never gets Japanese forms.
- **A fallback `FontAsset` must be built from an IMPORTED `Font`** - one made from a file path
  (`CreateFontAsset(string path, ...)`) is not drawn at all under the Advanced Text Generator, not even
  its Latin. Measured in Play mode, Unity 6000.6.0f1, 2026-09-28.

## Every build carries Chinese and Japanese, cut to the common set of each script

No per-region build, no language pack. `Helpers/Fonts/build_cjk_fonts.py` makes the six TTFs from
Google's variable originals (kept in `Helpers/Fonts/Sources/`): SC = GB2312, 6763 hanzi, 2.45 MB per
face; TC = every Big5 hanzi, 13051, 5.05 MB per face; JP = JIS X 0208 kanji, 6355, 2.63 MB per face.
Chinese alone was 15 MB for its four instead of 35.5; Japanese adds 5.3 MB.

- **The faces need not each hold the union** - all sit in the chain, so one covers another
  (16281 ideographs together). Kana is in all three; JP exists for the Japanese FORMS of shared
  ideographs and for shinjitai (広 気 図) neither Chinese set holds - and anything rarer is drawn by the OS font, which ends the chain of both
  text engines (the script's PROBE, `U+4E02 丂`, is the check).
- **The weights are STATIC instances** (`wght` 400 and 700): the variable files default to 100, and UI
  Toolkit draws a variable font at its default, so the ideographs came out hairline next to JetBrains
  Mono's 400.
- Rerunning the script is `Helpers/Fonts/README.md`.

## Level text takes the same fonts a second time, Regular only

UniText does not read a TTF: a `UniTextFont` embeds its own zstd copy, so
`Assets/Art/Fonts/Fallback/NotoSans{SC,TC,JP}-Regular.asset` ship more again (SC and TC about 3.8 MB,
JP 2.7 MB as asset YAML), and bold level text
is UniText's synthetic bold rather than another copy.

- They form `CJKFallbackStack.asset` (SC family tagged `zh-Hans`, TC `zh-Hant`, JP `ja`), which is
  `GameText.prefab`'s `fontStack` - the fallback under every preset and every font a level brings,
  since `TextsProvider` only ever sets `.Font`. `GamePlayer`'s `TextCharacterCache` copies the stack
  onto its warm slots.
- **The Han choice there is not a reorder but `UniTextSettings.Language`**, which `SettingsApplier`
  sets to `zh-Hans`/`zh-Hant`/`ja` for a Chinese or Japanese reader (`HanScript.Tag`) and hands back
  as authored for everyone else and on `Dispose`.
