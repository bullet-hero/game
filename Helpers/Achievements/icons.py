"""Draws every achievement icon into Assets/Art/Sprites/Achievements/<id>.png (and hidden.png).

    python Helpers/Achievements/icons.py

Run from the repository root; Pillow is the one dependency. Flat geometry in the game's own register:
a square in the group's colour, one white glyph, and pips for the tier. No alpha channel - Steam takes
none - so the square is the whole icon; the glyph stays inside the inscribed circle, since Play Games
masks an icon to one. Then, in Unity: reimport the folder and run Tools/Achievements/Fill Icon Set. A
new catalog entry needs a line in ICONS.
"""

import math
import os
import re

from PIL import Image, ImageDraw

SIZE = 512
SCALE = 4
S = SIZE * SCALE
OUT = os.path.join('Assets', 'Art', 'Sprites', 'Achievements')
CATALOG = os.path.join('Assets', 'Code', 'Services', 'Shared', 'Achievements', 'AchievementCatalog.cs')

WHITE = (247, 247, 242, 255)

# Group -> (disc, inner disc, glyph accent). Flat, saturated enough to read on the game's dark UI and
# distinct in grayscale too (Play draws a locked icon desaturated).
GROUPS = {
    'first':       ((46, 168, 138, 255), (78, 214, 180, 255), (22, 96, 78, 255)),
    'clears':      ((40, 110, 214, 255), (77, 157, 255, 255), (20, 60, 130, 255)),
    'mastery':     ((206, 150, 30, 255), (242, 193, 78, 255), (120, 82, 10, 255)),
    'persistence': ((196, 66, 70, 255), (239, 100, 97, 255), (110, 30, 36, 255)),
    'avatar':      ((40, 160, 192, 255), (98, 217, 240, 255), (16, 92, 112, 255)),
    'creator':     ((122, 82, 206, 255), (167, 123, 243, 255), (66, 40, 128, 255)),
    'secret':      ((168, 52, 112, 255), (226, 85, 155, 255), (96, 24, 62, 255)),
    'hidden':      ((52, 52, 62, 255), (78, 78, 92, 255), (34, 34, 40, 255)),
}


def u(v):
    """Design units (0-1000 across the icon) to pixels on the supersampled canvas."""
    return v * S / 1000.0


def pts(points):
    return [(u(x), u(y)) for x, y in points]


class Icon:
    def __init__(self, group):
        self.disc, self.inner, self.accent = GROUPS[group]
        self.image = Image.new('RGBA', (S, S), self.inner)
        self.draw = ImageDraw.Draw(self.image)
        # A darker lower band gives the flat square its one fold, the game's own two-tone shapes.
        self.draw.polygon(pts([(0, 1000), (1000, 1000), (1000, 640), (0, 900)]), fill=self.disc)

    # Primitives, all in design units.
    def circle(self, cx, cy, r, fill=WHITE):
        self.draw.ellipse([u(cx - r), u(cy - r), u(cx + r), u(cy + r)], fill=fill)

    def ring(self, cx, cy, r, width, fill=WHITE):
        self.draw.ellipse([u(cx - r), u(cy - r), u(cx + r), u(cy + r)], outline=fill, width=int(u(width)))

    def arc(self, cx, cy, r, start, end, width, fill=WHITE):
        self.draw.arc([u(cx - r), u(cy - r), u(cx + r), u(cy + r)], start, end, fill=fill, width=int(u(width)))

    def poly(self, points, fill=WHITE):
        self.draw.polygon(pts(points), fill=fill)

    def rect(self, x0, y0, x1, y1, fill=WHITE, radius=0):
        self.draw.rounded_rectangle([u(x0), u(y0), u(x1), u(y1)], radius=u(radius), fill=fill)

    def line(self, points, width, fill=WHITE):
        self.draw.line(pts(points), fill=fill, width=int(u(width)), joint='curve')
        for x, y in (points[0], points[-1]):
            self.circle(x, y, width / 2, fill)

    def pips(self, count, total=None):
        """The tier: filled dots along the bottom, out of `total` when given."""
        total = total or count
        gap = 70
        x0 = 500 - gap * (total - 1) / 2
        for i in range(total):
            fill = WHITE if i < count else self.accent
            self.circle(x0 + gap * i, 800, 24, fill)

    def save(self, name):
        self.image.resize((SIZE, SIZE), Image.LANCZOS).convert('RGB').save(os.path.join(OUT, name + '.png'))


# Glyphs. Each draws into the 1000-unit square, glyph mass centred a little above the middle.

def check(i):
    i.line([(300, 500), (440, 640), (710, 360)], 80)


def flag(i, y=0):
    i.rect(330, 260 + y, 380, 720 + y, radius=20)
    i.poly([(380, 270 + y), (700, 380 + y), (380, 490 + y)])


def devices(i):
    i.rect(250, 330, 520, 600, radius=50)
    i.rect(430, 420, 760, 690, fill=i.accent, radius=60)
    i.circle(530, 555, 32)
    i.circle(660, 555, 32)
    i.rect(330, 410, 440, 520, fill=i.accent, radius=16)


def shield(i):
    i.poly([(500, 240), (720, 320), (700, 540), (500, 720), (300, 540), (280, 320)])
    i.poly([(500, 360), (580, 470), (500, 580), (420, 470)], fill=i.accent)


def heart(i):
    i.circle(410, 420, 120)
    i.circle(590, 420, 120)
    i.poly([(300, 470), (700, 470), (500, 700)])


def chevrons(i):
    for dx in (0, 190):
        i.poly([(280 + dx, 290), (380 + dx, 290), (540 + dx, 480), (380 + dx, 670), (280 + dx, 670),
                (440 + dx, 480)])


def skull(i):
    i.circle(500, 440, 210)
    i.rect(380, 520, 620, 690, radius=40)
    i.circle(420, 450, 62, fill=i.accent)
    i.circle(580, 450, 62, fill=i.accent)
    for x in (440, 500, 560):
        i.rect(x - 12, 600, x + 12, 690, fill=i.accent)


def mountain(i):
    i.poly([(220, 700), (450, 330), (680, 700)])
    i.poly([(480, 700), (640, 460), (800, 700)], fill=i.accent)
    i.rect(440, 210, 460, 340, radius=8)
    i.poly([(460, 215), (560, 250), (460, 290)])


def flame(i):
    i.poly([(500, 220), (660, 420), (690, 560), (620, 690), (500, 730), (380, 690), (310, 560), (340, 420)])
    i.poly([(500, 430), (580, 560), (550, 660), (500, 690), (450, 660), (420, 560)], fill=i.accent)


def clock(i):
    i.ring(500, 470, 230, 60)
    i.line([(500, 470), (500, 330)], 50)
    i.line([(500, 470), (610, 540)], 50)


def bolt(i):
    i.poly([(560, 200), (330, 520), (480, 520), (430, 760), (680, 420), (520, 420)])


def path(i):
    for k, (x, y) in enumerate([(270, 640), (360, 560), (450, 520), (540, 470), (620, 400), (680, 320)]):
        i.circle(x, y, 26 + k * 4)
    i.circle(720, 260, 70)


def plus_square(i):
    i.rect(290, 260, 710, 680, radius=70)
    i.rect(470, 340, 530, 600, fill=i.accent, radius=20)
    i.rect(370, 440, 630, 500, fill=i.accent, radius=20)


def play_square(i):
    i.rect(290, 260, 710, 680, radius=70)
    i.poly([(440, 360), (620, 470), (440, 580)], fill=i.accent)


def stack(i, layers):
    for k in range(layers):
        y = 560 - k * 110
        fill = WHITE if k == layers - 1 else i.accent
        i.poly([(500, y - 120), (720, y), (500, y + 120), (280, y)], fill=fill)


def shapes(i):
    i.circle(370, 560, 110)
    i.poly([(620, 280), (750, 500), (490, 500)])
    i.rect(300, 260, 470, 430, fill=i.accent, radius=20)


def gear(i):
    for k in range(8):
        a = k * math.pi / 4
        cx, cy = 500 + 215 * math.cos(a), 470 + 215 * math.sin(a)
        i.circle(cx, cy, 60)
    i.circle(500, 470, 210)
    i.circle(500, 470, 80, fill=i.accent)


def sparkle(i):
    i.poly([(470, 220), (530, 420), (730, 470), (530, 520), (470, 720), (410, 520), (210, 470), (410, 420)])
    i.poly([(680, 220), (700, 290), (770, 310), (700, 330), (680, 400), (660, 330), (590, 310), (660, 290)])


def hourglass(i):
    i.rect(300, 230, 700, 280, radius=20)
    i.rect(300, 660, 700, 710, radius=20)
    i.poly([(340, 280), (660, 280), (520, 470), (660, 660), (340, 660), (480, 470)])
    i.poly([(400, 660), (600, 660), (500, 560)], fill=i.accent)


def pencil(i):
    i.poly([(620, 220), (740, 340), (420, 660), (300, 540)])
    i.poly([(300, 540), (420, 660), (260, 700)], fill=i.accent)
    i.poly([(620, 220), (740, 340), (690, 390), (570, 270)], fill=i.accent)


def near_bar(i):
    i.rect(220, 400, 780, 540, fill=i.accent, radius=70)
    i.rect(250, 430, 690, 510, radius=40)
    i.poly([(712, 300), (788, 300), (750, 370)])


def enso(i):
    i.arc(500, 470, 220, 345, 655, 70)


def spiral(i):
    # Stamped, not a polyline: hundreds of short segments leave gaps at every joint.
    for k in range(0, 1500):
        t = k / 1499 * 3 * math.pi
        r = 15 + 23 * t
        i.circle(500 + r * math.cos(t), 470 + r * math.sin(t), 24)


def trash(i):
    i.rect(300, 260, 700, 310, radius=20)
    i.rect(450, 220, 550, 270, radius=20)
    i.poly([(330, 330), (670, 330), (630, 720), (370, 720)])
    for x in (440, 500, 560):
        i.rect(x - 14, 400, x + 14, 650, fill=i.accent, radius=10)


def question(i):
    i.arc(500, 380, 130, 180, 400, 70)
    i.line([(600, 470), (500, 540), (500, 600)], 70)
    i.circle(500, 700, 48)


# id -> (group, glyph, tier, tiers).
ICONS = {
    'tutorial_done': ('first', check, 0, 0),
    'first_clear': ('first', flag, 0, 0),
    'two_devices': ('first', devices, 0, 0),
    'clears_5': ('clears', flag, 1, 4),
    'clears_25': ('clears', flag, 2, 4),
    'clears_100': ('clears', flag, 3, 4),
    'clears_250': ('clears', flag, 4, 4),
    'flawless_1': ('mastery', shield, 1, 2),
    'flawless_10': ('mastery', shield, 2, 2),
    'one_life_1': ('mastery', heart, 1, 2),
    'one_life_10': ('mastery', heart, 2, 2),
    'fast_clear': ('mastery', chevrons, 0, 0),
    'deaths_100': ('persistence', skull, 1, 3),
    'deaths_1000': ('persistence', skull, 2, 3),
    'deaths_10000': ('persistence', skull, 3, 3),
    'stubborn': ('persistence', mountain, 0, 0),
    'streak_5': ('persistence', flame, 1, 2),
    'streak_20': ('persistence', flame, 2, 2),
    'hours_10': ('persistence', clock, 1, 2),
    'hours_100': ('persistence', clock, 2, 2),
    'dashes_1000': ('avatar', bolt, 1, 2),
    'dashes_10000': ('avatar', bolt, 2, 2),
    'distance': ('avatar', path, 0, 0),
    'first_level': ('creator', plus_square, 0, 0),
    'author_test': ('creator', play_square, 0, 0),
    'levels_10': ('creator', lambda i: stack(i, 2), 1, 2),
    'levels_50': ('creator', lambda i: stack(i, 3), 2, 2),
    'objects_1000': ('creator', shapes, 1, 2),
    'objects_10000': ('creator', shapes, 2, 2),
    'operations_1000': ('creator', gear, 1, 2),
    'operations_10000': ('creator', gear, 2, 2),
    'polisher': ('creator', sparkle, 0, 0),
    'level_marathon': ('creator', hourglass, 0, 0),
    'editor_hours_10': ('creator', pencil, 1, 2),
    'editor_hours_50': ('creator', pencil, 2, 2),
    'so_close': ('secret', near_bar, 0, 0),
    'zen_clear': ('secret', enso, 0, 0),
    'obsessed': ('secret', spiral, 0, 0),
    'perfectionist': ('secret', trash, 0, 0),
}


def main():
    catalog = re.findall(r'new AchievementDefinition\("([a-z0-9_]+)"', open(CATALOG, encoding='utf-8').read())
    missing = [id for id in catalog if id not in ICONS]
    extra = [id for id in ICONS if id not in catalog]
    if missing or extra:
        raise SystemExit(f'ICONS and the catalog disagree - missing: {missing}, unknown: {extra}')

    os.makedirs(OUT, exist_ok=True)
    for id in catalog:
        group, glyph, tier, tiers = ICONS[id]
        icon = Icon(group)
        glyph(icon)
        if tiers:
            icon.pips(tier, tiers)
        icon.save(id)

    hidden = Icon('hidden')
    question(hidden)
    hidden.save('hidden')
    print(f'{len(catalog)} icons and hidden.png written to {OUT}')


if __name__ == '__main__':
    main()
