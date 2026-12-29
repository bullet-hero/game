"""Generates every Traditional Chinese (zh-Hant) copy from its Simplified one (zh).

    pip install opencc
    python Helpers/Localization/zh_hant.py

Run from the repository root. OpenCC's `s2twp` profile: Traditional characters with Taiwan
vocabulary. Three outputs, each overwritten whole:

    DocsPublic/game/zh.yaml      -> DocsPublic/game/zh-Hant.yaml      (the UI strings)
    DocsPublic/frontend/zh.yaml  -> DocsPublic/frontend/zh-Hant.yaml  (the site's own strings)
    DocsPublic/zh/               -> DocsPublic/zh-Hant/               (every page)

zh-Hant is GENERATED: a fix goes into the zh source, never into the output. The UI strings are
written the way the game's Export writes them (batches.py's writer), so Import then Export
moves no bytes.
"""

import os
import re
import shutil
import sys

import opencc

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from batches import BOM, ROOT, format_value, parse, read_text  # noqa: E402

DOCS = os.path.join(ROOT, 'DocsPublic')
SOURCE = 'zh'
TARGET = 'zh-Hant'

converter = opencc.OpenCC('s2twp')


def convert(text):
    # A site link in a hint goes to the Traditional site.
    return converter.convert(text).replace(f'bullethero.vertoker.net/{SOURCE}/', f'bullethero.vertoker.net/{TARGET}/')


def write(path, text, bom, newline):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    body = newline.join(text.split('\n'))
    with open(path, 'w', encoding='utf-8', newline='') as f:
        f.write((BOM if bom else '') + body)


def split_bom(text):
    bom = text.startswith(BOM)
    text = text[1:] if bom else text
    newline = '\r\n' if '\r\n' in text else '\n'
    return text.replace('\r\n', '\n'), bom, newline


def game_strings():
    path = os.path.join(DOCS, 'game', f'{SOURCE}.yaml')
    raw = read_text(path)
    text, bom, newline = split_bom(raw)
    values, _ = parse(raw, os.path.relpath(path, ROOT))

    header = [line for line in text.split('\n') if line.startswith('#')][:1]
    header = [line.replace(f'UI strings - {SOURCE}.', f'UI strings - {TARGET}.', 1) for line in header]

    out = list(header)
    for key in sorted(values, key=lambda k: k.encode('utf-16-be')):
        out.append(f'{key}: {format_value(convert(values[key]))}')
    write(os.path.join(DOCS, 'game', f'{TARGET}.yaml'), '\n'.join(out) + '\n', bom, newline)
    return len(values)


def site_strings():
    text, bom, newline = split_bom(read_text(os.path.join(DOCS, 'frontend', f'{SOURCE}.yaml')))
    text = convert(text).replace('in Simplified Chinese', 'in Traditional Chinese', 1)
    text = re.sub(r'^  name: .*$', '  name: 繁體中文', text, count=1, flags=re.M)
    text = re.sub(r'^  locale: .*$', '  locale: zh-TW', text, count=1, flags=re.M)
    write(os.path.join(DOCS, 'frontend', f'{TARGET}.yaml'), text, bom, newline)


def pages():
    source = os.path.join(DOCS, SOURCE)
    target = os.path.join(DOCS, TARGET)
    if os.path.isdir(target):
        shutil.rmtree(target)

    count = 0
    for directory, _, files in os.walk(source):
        for name in files:
            path = os.path.join(directory, name)
            if not name.endswith('.md'):
                sys.exit(f'refused: not a page: {os.path.relpath(path, ROOT)}')
            text, bom, newline = split_bom(read_text(path))
            write(os.path.join(target, os.path.relpath(path, source)), convert(text), bom, newline)
            count += 1
    return count


def main():
    keys = game_strings()
    site_strings()
    count = pages()
    print(f'{TARGET}: {keys} UI string(s), site strings, {count} page(s)')


if __name__ == '__main__':
    main()
