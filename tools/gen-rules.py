"""Writes rebrand/<App>.json from patches/: the renames the FRo patch makes, as rules
FRo-Rebrand.ps1 can apply to newer upstream code.

A rule is a whole token of the original (Windhawk, argus.exe, dev.argus.taskmanager ...)
and the token the patch puts in its place. Only renames are kept: the old token names
the original app and the new one names FRo or F4RIS, and a token the patch turns into
different things in different places (windhawk -> FRoMods / FRo-Mods) is left out.

    python tools/gen-rules.py
"""
import collections, difflib, json, os, re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
APPS = {
    'TManager': ('fro-tmanager-full.patch', r'argus', ['locales/**/*.json']),
    # FRo Files names itself in every text when it shows it (i18n.rs, brand()), and its
    # Turkish texts are the keys of the translations: its language files are not swept
    'Files':    ('fro-files-full.patch', r'rustyfiles|directlook|gelen medya', []),
    'Photos':   ('fro-photos-full.patch', r'imageglass', []),
    'Notes':    ('fro-notes-full.patch', r'notepads|jackie liu', ['src/Notepads/Strings/**/*.resw']),
    'Player':   ('fro-player-full.patch', r'screenbox|tung h\.', ['Screenbox/Strings/**/*.resw']),
    'Mods':     ('fro-mods-full.patch', r'windhawk|ramen software', ['src/windhawk-frontend/apps/windhawk-frontend/src/locales/**/*.json', 'src/windhawk/app/rsrc.rc']),
}
# Rules the patch cannot show, because the original wrote these lines after the pinned commit:
# the names of the programs (bin targets) in rustyfiles' build script
EXTRA = {
    'Files': {
        'rustc-link-arg-bin=rustyfiles': 'rustc-link-arg-bin=FRoFiles',
        'rustc-link-arg-bin=directlook': 'rustc-link-arg-bin=FRoLook',
        '"rustyfiles.rc", "rustyfiles")': '"rustyfiles.rc", "FRoFiles")',
        '"directlook.rc", "directlook")': '"directlook.rc", "FRoLook")',
    },
}
TOKEN = re.compile(r"[A-Za-z0-9_.\-]+|\s+|.")
NEW = re.compile(r'fro|f4ris', re.I)


def renames(patch):
    pairs = collections.Counter()
    minus, plus = [], []

    def flush():
        nonlocal minus, plus
        if minus and plus and len(minus) == len(plus):
            for a, b in zip(minus, plus):
                ta, tb = TOKEN.findall(a), TOKEN.findall(b)
                for op, i1, i2, j1, j2 in difflib.SequenceMatcher(None, ta, tb, autojunk=False).get_opcodes():
                    if op == 'replace':
                        x, y = ''.join(ta[i1:i2]).strip(), ''.join(tb[j1:j2]).strip()
                        if x and y and len(x) < 80 and len(y) < 80:
                            pairs[(x, y)] += 1
        minus, plus = [], []

    with open(patch, encoding='utf-8', errors='replace') as f:
        for line in f:
            if line.startswith(('---', '+++', 'diff --git', 'index ', 'GIT binary', 'literal ', 'delta ')):
                flush()
            elif line.startswith('-'):
                if plus:
                    flush()
                minus.append(line[1:].rstrip('\r\n'))
            elif line.startswith('+'):
                plus.append(line[1:].rstrip('\r\n'))
            else:
                flush()
    flush()
    return pairs


for app, (patch, old, sweep) in APPS.items():
    pairs = renames(os.path.join(ROOT, 'patches', patch))
    by_old = collections.defaultdict(collections.Counter)
    for (a, b), n in pairs.items():
        if re.search(old, a, re.I) and not re.search(old, b, re.I) and NEW.search(b) and not re.search(r'[\s"\'`{}()\[\];,<>=]', a.strip('.')):
            by_old[a][b] += n
    rules = {}
    for a, tos in by_old.items():
        b, n = tos.most_common(1)[0]
        if n / sum(tos.values()) < 0.8 or not re.fullmatch(r'[A-Za-z0-9 _.\-]+', b):
            continue
        # what is around the old name stays (argus.exe -> FRoTManager.exe), unless the
        # patch makes the same change in several places (ArgusPrivileged -> FRoTManagerService)
        m = re.search(old, a, re.I)
        # not the bare lower-case name, which is also the name of modules in the code
        # (argus::, windhawk_api), nor a name glued to a letter before it (\nArgus)
        if a.strip('.-') == a[m.start():m.end()].lower() or (m.start() and a[m.start() - 1].isalpha()):
            continue
        if (b.startswith(a[:m.start()]) and b.endswith(a[m.end():])) or n >= 3:
            rules[a] = b
    # a token with a trailing full stop is the token at the end of a sentence
    rules = {a: b for a, b in rules.items() if not (a.endswith('.') and a[:-1] in rules)}
    rules.update(EXTRA.get(app, {}))
    out = {
        'app': app,
        'old': old,
        'sweep': sweep,
        'rules': [[a, rules[a]] for a in sorted(rules, key=lambda k: (-len(k), k))],
    }
    with open(os.path.join(ROOT, 'rebrand', app + '.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
        f.write('\n')
    print(app, len(rules), 'rules')
