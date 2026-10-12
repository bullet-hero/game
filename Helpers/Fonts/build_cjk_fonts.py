"""Cuts the bundled CJK fallback fonts out of Google's variable Noto Sans SC/TC/JP/KR.

Every build ships Chinese, Japanese and Korean, so the fonts are cut to the COMMON set of each script and
the OS font covers the long tail (both UI Toolkit and UniText end their fallback chain in the OS font):

    SC = GB2312 hanzi (6763)    TC = every Big5 hanzi (13051)    JP = JIS X 0208 kanji (6355)
    KR = every modern Hangul syllable (11172) and the jamo, nothing else

The faces do not each need the union - all are in the fallback chain, so a character missing from
one is found in another. JP exists for the Japanese FORMS of shared ideographs and for shinjitai. KR
holds no Han and no punctuation: it shares no codepoint with the other faces, so the fallback ORDER
never decides a Korean glyph and nothing reorders for a Korean reader.
Output overwrites Assets/Art/Fonts/Sources/NotoSans{SC,TC,JP,KR}-{Regular,Bold}.ttf in place, which keeps
the .meta GUIDs the UI Toolkit FontAssets reference.

Requires: Python 3, fontTools. No network. See README.md for what to redo in the Editor afterwards.
"""

import io
import os
import sys

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

HERE = os.path.dirname(os.path.abspath(__file__))
SOURCES = os.path.join(HERE, "Sources")
OUTPUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Art", "Fonts", "Sources"))

WEIGHTS = {"Regular": 400, "Bold": 700}

# Punctuation, CJK symbols, kana, bopomofo, vertical and compatibility forms, full/half width.
COMMON_RANGES = [
    (0x2000, 0x206F), (0x3000, 0x303F), (0x3040, 0x30FF), (0x3100, 0x312F),
    (0x31A0, 0x31BF), (0xFE10, 0xFE1F), (0xFE30, 0xFE4F), (0xFF00, 0xFFEF),
]

HAN_FIRST, HAN_LAST = 0x4E00, 0x9FFF

# Hangul syllables, jamo, compatibility jamo.
HANGUL_RANGES = [(0xAC00, 0xD7A3), (0x1100, 0x11FF), (0x3130, 0x318F)]

# The per-face ceiling a correct charset stays under; anything larger means the set is wrong.
MAX_BYTES = {"SC": 2_500_000, "TC": 5_100_000, "JP": 2_800_000, "KR": 4_500_000}


def ranges(pairs):
    result = set()
    for first, last in pairs:
        result.update(range(first, last + 1))
    return result


def common():
    return ranges(COMMON_RANGES)


def hangul():
    return ranges(HANGUL_RANGES)


def decode_all(encoding, leads, trails):
    result = set()
    for lead in leads:
        for trail in trails:
            try:
                result.add(ord(bytes([lead, trail]).decode(encoding)))
            except UnicodeDecodeError:
                pass
    return result


def gb2312_hanzi():
    return decode_all("gb2312", range(0xB0, 0xF8), range(0xA1, 0xFF))


def big5_hanzi():
    trails = list(range(0x40, 0x7F)) + list(range(0xA1, 0xFF))
    return {c for c in decode_all("big5", range(0xA4, 0xFA), trails) if HAN_FIRST <= c <= HAN_LAST}


def jis_x0208_kanji():
    return {c for c in decode_all("euc_jp", range(0xB0, 0xF5), range(0xA1, 0xFF)) if HAN_FIRST <= c <= HAN_LAST}


def han_count(codepoints):
    return sum(1 for c in codepoints if HAN_FIRST <= c <= HAN_LAST)


def syllable_count(codepoints):
    return sum(1 for c in codepoints if 0xAC00 <= c <= 0xD7A3)


def build(script, codepoints):
    source = os.path.join(SOURCES, f"NotoSans{script}-VariableFont_wght.ttf")
    ok = True
    for style, weight in WEIGHTS.items():
        font = instancer.instantiateVariableFont(TTFont(source), {"wght": weight}, updateFontNames=True)

        options = subset.Options()
        options.layout_features = ["*"]
        options.name_IDs = ["*"]
        options.notdef_outline = True
        options.hinting = False
        subsetter = subset.Subsetter(options)
        subsetter.populate(unicodes=codepoints)
        subsetter.subset(font)

        buffer = io.BytesIO()
        font.save(buffer)
        data = buffer.getvalue()
        target = os.path.join(OUTPUT, f"NotoSans{script}-{style}.ttf")
        with open(target, "wb") as file:
            file.write(data)

        within = len(data) <= MAX_BYTES[script]
        ok &= within
        print(f"{os.path.basename(target)}: {han_count(codepoints)} hanzi, "
              f"{syllable_count(codepoints)} Hangul syllables, {len(data):,} bytes"
              + ("" if within else f"  OVER {MAX_BYTES[script]:,}"))
    return ok


def main():
    # The probe is printed as a character too, and a Windows console defaults to a legacy code page.
    sys.stdout.reconfigure(encoding="utf-8")

    sc = gb2312_hanzi() | common()
    tc = big5_hanzi() | common()
    jp = jis_x0208_kanji() | common()
    kr = hangul()

    probe = next(c for c in range(HAN_FIRST, HAN_LAST + 1) if c not in sc and c not in tc and c not in jp)
    print(f"union: {han_count(sc | tc | jp)} hanzi; probe (in no face, drawn by the OS font): "
          f"U+{probe:04X} {chr(probe)}")

    ok = build("SC", sc) & build("TC", tc) & build("JP", jp) & build("KR", kr)
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
