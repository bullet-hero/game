"""Batch tooling for translating the UI strings (DocsPublic/game/<lang>.yaml) - zh, ja, ko, es, pt, de, fr.

Three commands, Python 3 standard library only, run from the repository root:

    python Helpers/Localization/batches.py <lang> split
    python Helpers/Localization/batches.py <lang> merge Temp/<lang>/out_07.yaml
    python Helpers/Localization/batches.py <lang> sheet

See README.md beside this file for the loop they belong to.

The reader and writer below are a copy of the game's own `StringsYaml` (Services.Editor), which
is the strict subset of YAML the string files use. They must stay exact inverses of it: `merge`
writes the whole file the way the game's Export would, so an Import after a merge and an Export
after that move no bytes. The Unity import is the strict check that follows every merge.
"""

import csv
import os
import re
import sys

ROOT = os.getcwd()
GAME = os.path.join(ROOT, 'DocsPublic', 'game')
EN = os.path.join(GAME, 'en.yaml')
RU = os.path.join(GAME, 'ru.yaml')

# The target language's files, set by configure() from the command line.
LANG = None
TARGET = None
GLOSSARY = None
OUT = None

BOM = '\ufeff'
BATCH_KEYS = 120
BATCH_CHARS = 8000

# The order of step D of Docs/Plans/CHINESE_TRANSLATION_PLAN_COMPLETED.md: smallest risk first, each group its
# own batches. A key's group is its scope, the text before the first '_'.
GROUPS = [
    ('root', 'menu', 'game', 'level', 'sandbox'),
    ('settings',),
    ('cmd', 'enum', 'field', 'op', 'rule', 'gen', 'mod', 'graph', 'editor-settings'),
    ('editor',),
    ('hint',),
]

KEY = re.compile(r'^[a-z0-9]+(?:-[a-z0-9]+)*(?:_[a-z0-9]+(?:-[a-z0-9]+)*){2,}$')
ESCAPES = {'\\': '\\', '"': '"', 'n': '\n', 't': '\t', 'r': '\r'}


class FormatError(Exception):
    pass


def read_text(path):
    with open(path, 'rb') as f:
        raw = f.read()
    return raw.decode('utf-8')


def parse(text, name):
    """The StringsYaml reader: '# comment', 'key: "quoted"', 'key: |-' + two-space lines."""
    if text.startswith(BOM):
        text = text[1:]
    lines = [line.rstrip('\r') for line in text.split('\n')]
    result = {}
    order = []
    i = 0
    while i < len(lines):
        line = lines[i]
        number = i + 1
        i += 1
        if not line or line[0] == '#':
            continue
        colon = line.find(': ')
        if colon <= 0:
            raise FormatError(f"{name}:{number}: expected 'key: value'")
        key = line[:colon]
        if not KEY.match(key):
            raise FormatError(f"{name}:{number}: key '{key}' breaks the grammar")
        if key in result:
            raise FormatError(f"{name}:{number}: duplicate key '{key}'")
        rest = line[colon + 2:]
        if rest == '|-':
            body = []
            while i < len(lines):
                current = lines[i]
                if current == '':
                    body.append('')
                elif current.startswith('  '):
                    body.append(current[2:])
                else:
                    break
                i += 1
            while body and body[-1] == '':
                body.pop()
            if not body:
                raise FormatError(f"{name}:{number}: a |- block with no lines")
            value = '\n'.join(body)
        elif len(rest) >= 2 and rest[0] == '"':
            value = parse_quoted(rest, name, number)
        else:
            raise FormatError(f'{name}:{number}: a value is either "quoted" or a |- block')
        result[key] = value
        order.append(key)
    return result, order


def parse_quoted(rest, name, number):
    out = []
    i = 1
    while i < len(rest):
        c = rest[i]
        if c == '"':
            if i != len(rest) - 1:
                raise FormatError(f'{name}:{number}: text after the closing quote')
            return ''.join(out)
        if c != '\\':
            out.append(c)
            i += 1
            continue
        i += 1
        if i >= len(rest):
            break
        if rest[i] not in ESCAPES:
            raise FormatError(f"{name}:{number}: unknown escape '\\{rest[i]}'")
        out.append(ESCAPES[rest[i]])
        i += 1
    raise FormatError(f'{name}:{number}: no closing quote')


def fits_block(value):
    if '\n' not in value or '\r' in value or '\t' in value:
        return False
    if value[0] == ' ' or value[-1] == '\n':
        return False
    return all(not line.endswith(' ') for line in value.split('\n'))


def format_value(value):
    if fits_block(value):
        return '|-' + ''.join('\n' + ('  ' + line if line else '') for line in value.split('\n'))
    escaped = (value.replace('\\', '\\\\').replace('"', '\\"').replace('\n', '\\n')
               .replace('\t', '\\t').replace('\r', '\\r'))
    return '"' + escaped + '"'


def read(path):
    return parse(read_text(path), os.path.relpath(path, ROOT))


def group_of(key):
    scope = key.split('_', 1)[0]
    for index, group in enumerate(GROUPS):
        if scope in group:
            return index
    return len(GROUPS)


def family_of(key):
    """The unit a batch never splits: scope + domain + the first word of the third segment
    (`hint_editor_timeline-local_body` -> `hint_editor_timeline`)."""
    parts = key.split('_')
    return '_'.join(parts[:2] + [parts[2].split('-')[0]])


def glossary_rows():
    rows = []
    for line in read_text(GLOSSARY).splitlines():
        if not line.startswith('| ') or line.startswith('| en ') or line.startswith('|---'):
            continue
        cells = [c.strip() for c in line.strip().strip('|').split('|')]
        if len(cells) >= 4:
            rows.append(cells[:4])
    return rows


def term_pattern(term):
    return re.compile(r'(?<![A-Za-z0-9])' + re.escape(term) + r'(?:s|es)?(?![A-Za-z0-9])', re.I)


def configure(lang):
    global LANG, TARGET, GLOSSARY, OUT
    LANG = lang
    TARGET = os.path.join(GAME, f'{lang}.yaml')
    GLOSSARY = os.path.join(GAME, f'{lang}-glossary.md')
    OUT = os.path.join(ROOT, 'Temp', lang)


def split():
    en, en_order = read(EN)
    ru, _ = read(RU)
    target, _ = read(TARGET)
    rows = glossary_rows()
    tag = re.compile(r'<[^>]*>')

    keys = sorted(en_order, key=lambda k: (group_of(k), k))
    families = []
    for key in keys:
        family = family_of(key)
        if families and families[-1][0] == family:
            families[-1][1].append(key)
        else:
            families.append((family, [key]))

    # A family bigger than a batch on its own (`hint_editor_inspector-*` is ~28k chars) falls back
    # to its full third segment, so `hint_editor_inspector-audio_header`/`_body` still stay together.
    split_families = []
    for family, members in families:
        if len(members) <= BATCH_KEYS and sum(len(en[k]) for k in members) <= BATCH_CHARS:
            split_families.append((family, members))
            continue
        for key in members:
            sub = '_'.join(key.split('_')[:3])
            if split_families and split_families[-1][0] == sub:
                split_families[-1][1].append(key)
            else:
                split_families.append((sub, [key]))
    families = split_families

    batches = []
    current = []
    current_group = None
    size = 0
    for family, members in families:
        group = group_of(members[0])
        chars = sum(len(en[k]) for k in members)
        if current and (group != current_group or len(current) + len(members) > BATCH_KEYS
                        or size + chars > BATCH_CHARS):
            batches.append(current)
            current = []
            size = 0
        current.extend(members)
        size += chars
        current_group = group
    if current:
        batches.append(current)

    os.makedirs(OUT, exist_ok=True)
    for index, batch in enumerate(batches, 1):
        text = ' '.join(tag.sub(' ', en[k]) for k in batch)
        used = [r for r in rows if term_pattern(r[0]).search(text)]
        lines = [f'# Batch {index:02d} of {len(batches)} - {len(batch)} keys, '
                 f'{sum(len(en[k]) for k in batch)} chars of en', '']
        lines += ['## Glossary rows used in this batch', '', f'| en | {LANG} | kind | note |', '|---|---|---|---|']
        lines += ['| ' + ' | '.join(r) + ' |' for r in used]
        lines += ['', '## Keys', '']
        for key in batch:
            lines.append(f'### {key}')
            lines.append('en: ' + format_value(en[key]))
            lines.append('ru: ' + format_value(ru.get(key, '')))
            if target.get(key):
                lines.append(f'{LANG}: ' + format_value(target[key]))
            lines.append('')
        path = os.path.join(OUT, f'batch_{index:02d}.md')
        with open(path, 'w', encoding='utf-8', newline='\n') as f:
            f.write('\n'.join(lines))
    print(f'{len(batches)} batches, {len(keys)} keys -> {os.path.relpath(OUT, ROOT)}')
    for index, batch in enumerate(batches, 1):
        print(f'  batch_{index:02d}: {len(batch):4d} keys, {sum(len(en[k]) for k in batch):5d} chars, '
              f'{batch[0]} .. {batch[-1]}')


def merge(path):
    en, _ = read(EN)
    incoming, incoming_order = read(path)
    unknown = [k for k in incoming_order if k not in en]
    if unknown:
        print(f'refused: {len(unknown)} key(s) not in en.yaml: {", ".join(unknown[:20])}', file=sys.stderr)
        sys.exit(1)

    text = read_text(TARGET)
    bom = text.startswith(BOM)
    newline = '\r\n' if '\r\n' in text else '\n'
    target, order = parse(text, os.path.basename(TARGET))
    header = [line.rstrip('\r') for line in (text[1:] if bom else text).split('\n') if line.startswith('#')][:1]

    changed = sum(1 for k in incoming_order if target.get(k, '') != incoming[k])
    target.update(incoming)

    out = list(header)
    for key in sorted(target, key=lambda k: k.encode('utf-16-be')):
        out.append(f'{key}: {format_value(target[key])}')
    body = newline.join('\n'.join(out).split('\n')) + newline
    with open(TARGET, 'w', encoding='utf-8', newline='') as f:
        f.write((BOM if bom else '') + body)
    print(f'merged {len(incoming_order)} key(s), {changed} changed -> {os.path.relpath(TARGET, ROOT)}')


def sheet():
    en, en_order = read(EN)
    target, _ = read(TARGET)
    back = {}
    if os.path.isdir(OUT):
        for name in sorted(os.listdir(OUT)):
            if name.startswith('back_') and name.endswith(('.md', '.yaml')):
                values, _ = read(os.path.join(OUT, name))
                back.update(values)
    notes = {}
    notes_path = os.path.join(OUT, 'notes.yaml')
    if os.path.exists(notes_path):
        notes, _ = read(notes_path)

    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, 'review.csv')
    with open(path, 'w', encoding='utf-8-sig', newline='') as f:
        writer = csv.writer(f)
        writer.writerow(['key', 'en', LANG, 'back_translation', 'reviewer_note'])
        for key in sorted(en_order, key=lambda k: (group_of(k), k)):
            writer.writerow([key, en[key], target.get(key, ''), back.get(key, ''), notes.get(key, '')])
    done = sum(1 for k in en_order if target.get(k))
    print(f'{os.path.relpath(path, ROOT)}: {len(en_order)} rows, {done} translated, {len(back)} back-translated')


def main():
    if len(sys.argv) < 3 or sys.argv[2] not in ('split', 'merge', 'sheet'):
        print(__doc__)
        sys.exit(2)
    configure(sys.argv[1])
    if not os.path.exists(TARGET):
        print(f'refused: {os.path.relpath(TARGET, ROOT)} does not exist', file=sys.stderr)
        sys.exit(1)
    try:
        if sys.argv[2] == 'split':
            split()
        elif sys.argv[2] == 'merge':
            if len(sys.argv) != 4:
                print('usage: batches.py <lang> merge <translated batch>', file=sys.stderr)
                sys.exit(2)
            merge(sys.argv[3])
        else:
            sheet()
    except FormatError as e:
        print(f'refused: {e}', file=sys.stderr)
        sys.exit(1)


if __name__ == '__main__':
    main()
