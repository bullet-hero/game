# CJK fallback fonts

`build_cjk_fonts.py` cuts the eight CJK fallback fonts every build ships out of Google's variable
Noto Sans SC/TC/JP/KR, kept here in `Sources/` (OFL, see `Assets/Art/Fonts/CREDITS.md`).

| Output (`Assets/Art/Fonts/Sources/`) | Character set | Size |
|---|---|---|
| `NotoSansSC-Regular.ttf`, `-Bold.ttf` | GB2312, 6763 hanzi | 2.45 MB each |
| `NotoSansTC-Regular.ttf`, `-Bold.ttf` | every Big5 hanzi, 13051 | 5.05 MB each |
| `NotoSansJP-Regular.ttf`, `-Bold.ttf` | JIS X 0208 kanji, 6355 | 2.63 MB each |
| `NotoSansKR-Regular.ttf`, `-Bold.ttf` | every modern Hangul syllable (11172) and the jamo | 2.70 MB each |

SC, TC and JP also carry CJK punctuation and symbols, kana, bopomofo, vertical and full/half-width forms.
The faces do not each need the union - all sit in the fallback chain, so a character missing from one
is found in another (16281 ideographs together). JP exists for the Japanese FORMS of the ideographs
the three share, and for the shinjitai (広 気 図) neither Chinese set has. Anything rarer is drawn by
the OS font, which ends the fallback chain of both text engines. The script prints a PROBE, the first
ideograph in no face (`U+4E02 丂`), for checking that the OS tail still works. KR carries Hangul and nothing else, so it shares no
codepoint with the other three and its place in the chain never matters.

Weights are static instances (`wght` 400 and 700): the variable files default to 100, and UI Toolkit
draws a variable font at its default, so the ideographs came out hairline. Hinting is dropped - both
engines render SDF.

## Rerunning

```
pip install fonttools
python Helpers/Fonts/build_cjk_fonts.py
```

It overwrites the eight TTFs in place (their `.meta` GUIDs are what the assets below reference) and
exits non-zero if a file comes out larger than its ceiling, which means the character set code is
wrong. Afterwards, in the Editor:

1. Refresh, then call `FontAsset.ClearFontAssetData(true)` on the eight
   `Assets/UI Toolkit/Text/NotoSans*-* SDF.asset` and save. A subset renumbers glyphs, so anything
   cached from the previous file is stale.
2. Recreate `Assets/Art/Fonts/Fallback/NotoSans{SC,TC,JP,KR}-Regular.asset` (select the TTF,
   `Assets > Create > UniText > Fonts > Font Asset`) and put them back into
   `Assets/Art/Fonts/Fallback/CJKFallbackStack.asset`. A UniText font embeds its own compressed copy of
   the font bytes when it is created, so it does not follow the TTF.

A rerun rewrites every output even when its glyphs did not change - fontTools stamps a fresh
`head.modified`. Restore the faces you did not mean to change with `git checkout` rather than
committing identical fonts.
