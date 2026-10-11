# Chinese text: the CJK fallback fonts

Split out of `Assets/Code/Services/Root/CLAUDE.md`, which keeps the summary and links here.

How the two text engines - UI Toolkit for the interface, UniText for level text - draw Chinese. The
font files themselves, their character sets and how to rebuild them: `Helpers/Fonts/README.md`.

## The interface: `PanelTextSettings.asset`

`Assets/UI Toolkit/Text/PanelTextSettings.asset` is **the panel's only source of CJK glyphs.** The
UI's one face is JetBrains Mono (`:root` in `Style.uss`), which has none; the global fallback list
holds dynamic `NotoSansSC-Regular SDF` then `NotoSansTC-Regular SDF`, each with its `-Bold SDF` in
weight slot 700, so a missing glyph is taken from Noto before UI Toolkit's last-resort OS fallback is
ever reached.

- **That order also decides the Han-unification form of every ideograph both fonts share**:
  Simplified wins, and `SettingsApplier` moves TC to the front for a Traditional reader
  (`HanScript.IsTraditional`), restoring the authored order in `Dispose`.
- **A fallback `FontAsset` must be built from an IMPORTED `Font`** - one made from a file path
  (`CreateFontAsset(string path, ...)`) is not drawn at all under the Advanced Text Generator, not even
  its Latin. Measured in Play mode, Unity 6000.6.0f1, 2026-09-28.

## Every build carries Chinese, cut to the common set of each script

No per-region build, no language pack. `Helpers/Fonts/build_cjk_fonts.py` makes the four TTFs from
Google's variable originals (kept in `Helpers/Fonts/Sources/`): SC = GB2312, 6763 hanzi, 2.45 MB per
face; TC = every Big5 hanzi, 13051, 5.05 MB per face; 15 MB for all four instead of 35.5.

- **The faces need not each hold the union** - both sit in the chain, so one covers the other
  (15431 hanzi together) - and anything rarer is drawn by the OS font, which ends the chain of both
  text engines (the script's PROBE, `U+4E02 丂`, is the check).
- **The weights are STATIC instances** (`wght` 400 and 700): the variable files default to 100, and UI
  Toolkit draws a variable font at its default, so the ideographs came out hairline next to JetBrains
  Mono's 400.
- Rerunning the script is `Helpers/Fonts/README.md`.

## Level text takes the same fonts a second time, Regular only

UniText does not read a TTF: a `UniTextFont` embeds its own zstd copy, so
`Assets/Art/Fonts/Fallback/NotoSans{SC,TC}-Regular.asset` ship about 3.8 MB more, and bold level text
is UniText's synthetic bold rather than another copy.

- They form `CJKFallbackStack.asset` (SC family tagged `zh-Hans`, TC `zh-Hant`), which is
  `GameText.prefab`'s `fontStack` - the fallback under every preset and every font a level brings,
  since `TextsProvider` only ever sets `.Font`. `GamePlayer`'s `TextCharacterCache` copies the stack
  onto its warm slots.
- **The Han choice there is not a reorder but `UniTextSettings.Language`**, which `SettingsApplier`
  sets to `zh-Hans`/`zh-Hant` for a Chinese reader (`HanScript.Tag`) and hands back as authored for
  everyone else and on `Dispose`.
