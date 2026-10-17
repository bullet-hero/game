"""Measure the Android boot: logcat milestones and the Unity main thread's atrace sections.

A Debug player writes every Unity profiler marker into the system trace, so `atrace` sees the whole boot
from `UnityInitApplication` on. Commands:

  capture OUT_DIR [--trace] [--runs N]   launch the game N times, save logcat (and an atrace) per run
  milestones LOGCAT...                   seconds from the Zygote line to each boot stage, one column per file
  tree TRACE [--min-top MS] [--min-child MS] [--depth N] [--from S] [--to S]
                                         the main thread's sections, nested, in time order
  under TRACE NAME [--depth N]           children of the first NAME section, merged by path
  calls TRACE NAME                       every NAME section: count, sum, median, the slowest ones

Needs `adb` on PATH for `capture` only. Docs/PROFILING.md, "The boot on Android".
"""
import argparse, os, re, statistics, subprocess, sys, time
from collections import defaultdict

PACKAGE = 'com.vertoker.BulletHero'
ACTIVITY = PACKAGE + '/com.unity3d.player.UnityPlayerGameActivity'
MAIN_THREAD = 'Unity Main Thre'  # atrace truncates task names to 15 characters

MILESTONES = [
    ('il2cpp', 'InitializeScriptEngine OK'),
    ('graphics', 'PlayerInitEngineGraphics OK'),
    ('scene', 'UnloadTime'),
    ('first render', 'LensFlareScreenSpace'),
    ('safe area', '[SafeAreaService]'),
    ('root entry', '[RootEntryPoint]: gv'),
    ('menu', 'Show StartMenuView'),
    ('fonts', 'CJK fallbacks loaded'),
]

LOGCAT_LINE = re.compile(r'\s*(\d+\.\d+)\s+(\d+)\s+(\d+)\s+(\w)\s+(.*)')
TRACE_LINE = re.compile(r'^\s*(.+?)-(\d+)\s+\(\s*(?:\d+|-+)\)\s+\[\d+\]\s+\S+\s+(\d+\.\d+): '
                        r'tracing_mark_write: ([BE])\|(\d+)(?:\|(.*))?$')


def adb(*args, **kwargs):
    env = dict(os.environ, MSYS_NO_PATHCONV='1')
    return subprocess.run(['adb', *args], env=env, **kwargs)


def wait_for_menu(timeout_s):
    proc = subprocess.Popen(['adb', 'logcat', '-v', 'epoch'], stdout=subprocess.PIPE, text=True,
                            encoding='utf-8', errors='replace')
    deadline = time.time() + timeout_s
    try:
        for line in proc.stdout:
            if 'Show StartMenuView' in line: return True
            if time.time() > deadline: return False
    finally:
        proc.kill()
    return False


def screen_ready():
    # A locked or dozing phone never brings the activity up, and the run measures nothing.
    window = adb('shell', 'dumpsys', 'window', capture_output=True, text=True).stdout
    power = adb('shell', 'dumpsys', 'power', capture_output=True, text=True).stdout
    return 'isKeyguardShowing=true' not in window and 'mWakefulness=Awake' in power


def capture(out_dir, runs, trace, bh=None):
    if not screen_ready(): sys.exit('the phone is locked or asleep: unlock it and keep the screen on')
    os.makedirs(out_dir, exist_ok=True)
    for run in range(1, runs + 1):
        adb('shell', 'am', 'force-stop', PACKAGE)
        adb('logcat', '-c')
        tracer = None
        if trace:
            out = open(os.path.join(out_dir, f'run{run}.atrace.txt'), 'w', encoding='utf-8')
            tracer = subprocess.Popen(['adb', 'shell', 'atrace', '-a', PACKAGE, '-t', '16', '-b', '65536',
                                       'gfx', 'view', 'am', 'sched'], stdout=out, text=True)
            time.sleep(1.5)
        extra = ['--es', 'bh', bh] if bh else []  # launch arguments: Docs/LAUNCH-ARGUMENTS.md
        adb('shell', 'am', 'start', '-n', ACTIVITY, *extra, stdout=subprocess.DEVNULL)
        seen = wait_for_menu(40)
        time.sleep(2)
        if tracer: tracer.wait()
        with open(os.path.join(out_dir, f'run{run}.logcat.txt'), 'w', encoding='utf-8') as log:
            adb('logcat', '-d', '-v', 'epoch', stdout=log, text=True)
        print(f'run {run} saved' + ('' if seen else ' - NO MENU within 40 s, do not use it'))
    adb('shell', 'am', 'force-stop', PACKAGE)


def milestones(paths):
    rows = []
    for path in paths:
        t0 = pid = None
        got = {}
        for raw in open(path, encoding='utf-8', errors='replace'):
            m = LOGCAT_LINE.match(raw)
            if not m: continue
            t, p, msg = float(m[1]), m[2], m[5]
            if t0 is None and 'Zygote' in msg and 'BulletHero' in msg:
                t0, pid = t, p
                continue
            if t0 is None or p != pid: continue
            for name, key in MILESTONES:
                if name not in got and key in msg:
                    got[name] = t - t0
        rows.append((os.path.basename(path), got))
    print(f'{"stage":14}' + ''.join(f'{r[0][:14]:>16}' for r in rows))
    for name, _ in MILESTONES:
        print(f'{name:14}' + ''.join(f'{r[1].get(name, float("nan")):16.3f}' for r in rows))


def read_sections(path):
    """The main thread's section forest: dicts with name, t0, t1, kids."""
    roots, stack, main = [], [], None
    for raw in open(path, encoding='utf-8', errors='replace'):
        m = TRACE_LINE.match(raw)
        if not m: continue
        task, tid, ts, kind, _, name = m.groups()
        if main is None:
            if task.strip() != MAIN_THREAD: continue
            main = tid
        if tid != main: continue
        ts = float(ts)
        if kind == 'B':
            node = {'name': name, 't0': ts, 't1': ts, 'kids': []}
            (stack[-1]['kids'] if stack else roots).append(node)
            stack.append(node)
        elif stack:
            stack.pop()['t1'] = ts
    if main is None: sys.exit(f'no "{MAIN_THREAD}" thread in {path}')
    return roots


def ms(node):
    return (node['t1'] - node['t0']) * 1000


def tree(path, min_top, min_child, depth, t_from, t_to):
    roots = read_sections(path)
    base = roots[0]['t0']

    def show(node, level):
        if ms(node) < (min_top if level == 0 else min_child): return
        print(f'{node["t0"] - base:8.3f}s {"  " * level}{node["name"][:110]}  {ms(node):.0f} ms')
        if level >= depth: return
        merged = defaultdict(list)
        for kid in node['kids']: merged[kid['name']].append(kid)
        for name, kids in merged.items():
            if len(kids) == 1:
                show(kids[0], level + 1)
            elif sum(ms(k) for k in kids) >= min_child:
                total = sum(ms(k) for k in kids)
                print(f'{kids[0]["t0"] - base:8.3f}s {"  " * (level + 1)}{name[:100]}  {total:.0f} ms, x{len(kids)}')

    for node in roots:
        if t_from <= node['t0'] - base <= t_to: show(node, 0)


def find(nodes, name):
    for node in nodes:
        if node['name'] == name: return node
        hit = find(node['kids'], name)
        if hit: return hit
    return None


def under(path, name, depth):
    target = find(read_sections(path), name)
    if target is None: sys.exit(f'no "{name}" section')
    acc = defaultdict(lambda: [0.0, 0])

    def walk(node, trail):
        for kid in node['kids']:
            key = trail + (kid['name'],)
            acc[key][0] += ms(kid)
            acc[key][1] += 1
            if len(key) < depth: walk(kid, key)

    walk(target, ())
    print(f'{name}: {ms(target):.0f} ms')
    for key, (total, count) in sorted(acc.items(), key=lambda kv: -kv[1][0])[:30]:
        if total >= 5: print(f'{total:8.1f} ms  x{count:<6} {" > ".join(key)[:150]}')


def calls(path, name):
    found = []

    def walk(nodes):
        for node in nodes:
            if node['name'] == name: found.append(node)
            walk(node['kids'])

    walk(read_sections(path))
    if not found: sys.exit(f'no "{name}" section')
    times = [ms(n) for n in found]
    slow = sorted(times, reverse=True)
    print(f'{name}: {len(times)} calls, {sum(times):.0f} ms, median {statistics.median(times):.2f} ms')
    print('slowest:', ', '.join(f'{t:.1f}' for t in slow[:12]))


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest='command', required=True)
    p = sub.add_parser('capture'); p.add_argument('out'); p.add_argument('--runs', type=int, default=3)
    p.add_argument('--trace', action='store_true'); p.add_argument('--bh', help='launch arguments, e.g. "--settings"')
    p = sub.add_parser('milestones'); p.add_argument('logs', nargs='+')
    p = sub.add_parser('tree'); p.add_argument('trace')
    p.add_argument('--min-top', type=float, default=40); p.add_argument('--min-child', type=float, default=15)
    p.add_argument('--depth', type=int, default=3)
    p.add_argument('--from', dest='t_from', type=float, default=-1e9)
    p.add_argument('--to', dest='t_to', type=float, default=1e9)
    p = sub.add_parser('under'); p.add_argument('trace'); p.add_argument('name')
    p.add_argument('--depth', type=int, default=3)
    p = sub.add_parser('calls'); p.add_argument('trace'); p.add_argument('name')
    a = parser.parse_args()

    if a.command == 'capture': capture(a.out, a.runs, a.trace, a.bh)
    elif a.command == 'milestones': milestones(a.logs)
    elif a.command == 'tree': tree(a.trace, a.min_top, a.min_child, a.depth, a.t_from, a.t_to)
    elif a.command == 'under': under(a.trace, a.name, a.depth)
    else: calls(a.trace, a.name)


if __name__ == '__main__':
    main()
