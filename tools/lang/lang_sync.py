"""Keeps scripts\\Hud\\Lang\\<code>.txt in step with the HUD's English lines.

    python tools\\lang\\lang_sync.py           add what's missing, write tools\\lang\\english.txt, print the counts
    python tools\\lang\\lang_sync.py --check   only print the counts (nothing written)

The English master is every key the language files have (in es.txt's order, the most complete file) plus the
lines in tools\\lang\\lines_*.tsv (English <tab> es <tab> fr <tab> de <tab> it <tab> pt-BR). Each file gets the lines it
doesn't have yet, appended once under the .tsv's section headings: translated where the .tsv has that language,
otherwise as "English = " with nothing after it, which the HUD skips (GTA6Hud's ViTr and ViExtras' Tr both ignore an
empty translation), so the line shows in English until someone fills it in. Existing lines are never changed.

tools\\lang\\english.txt is the master as "English = " lines: copy it to a new <code>.txt to start a language.
"""
import glob
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
LANG = os.path.join(ROOT, 'scripts', 'Hud', 'Lang')
COLS = ['es', 'fr', 'de', 'it', 'pt-BR']
PART = '# ---- part 3: what 3.0 added ----'


def keys_of(text):
    out = []
    for line in text.split('\n'):
        line = line.rstrip('\r')
        if not line or line[0] in '#;':
            continue
        eq = line.find(' = ')
        if eq <= 0:
            # "KEY =" with the trailing space trimmed: still a key, untranslated
            if line.endswith(' ='):
                out.append((line[:-2].strip(), ''))
            continue
        out.append((line[:eq].strip(), line[eq + 3:].strip()))
    return out


def read_tsv():
    rows = []   # (section or None, english, {lang: text})
    for path in sorted(glob.glob(os.path.join(HERE, 'lines_*.tsv'))):
        for raw in open(path, encoding='utf-8').read().split('\n'):
            raw = raw.rstrip('\r')
            if not raw:
                continue
            if raw.startswith('# ----'):
                rows.append((raw, None, None))
                continue
            if raw.startswith('#'):
                continue
            f = raw.split('\t')
            tr = {COLS[i]: f[i + 1].strip() for i in range(len(COLS)) if i + 1 < len(f) and f[i + 1].strip()}
            rows.append((None, f[0].strip(), tr))
    return rows


def main():
    check = '--check' in sys.argv
    rows = read_tsv()
    files = sorted(glob.glob(os.path.join(LANG, '*.txt')))
    files = [f for f in files if not os.path.basename(f).startswith('missing')]
    texts = {os.path.basename(f)[:-4]: open(f, encoding='utf-8', newline='').read() for f in files}

    # the master: es.txt's keys in order, any other file's extra keys, then the .tsv's
    master, seen = [], set()
    order = ['es'] + [c for c in texts if c != 'es']
    for code in order:
        for k, _ in keys_of(texts[code]):
            if k not in seen:
                seen.add(k)
                master.append(k)
    for sec, en, _ in rows:
        if en and en not in seen:
            seen.add(en)
            master.append(en)

    if not check:
        for code, text in texts.items():
            have = {k for k, _ in keys_of(text)}
            nl = '\r\n' if '\r\n' in text else '\n'
            add, pending_sec, any_added = [], None, False
            for sec, en, tr in rows:
                if sec:
                    pending_sec = sec
                    continue
                if en in have:
                    continue
                if not any_added and PART not in text:
                    add += ['', PART]
                any_added = True
                if pending_sec:
                    add += ['', pending_sec]
                    pending_sec = None
                add.append(en + ' = ' + tr.get(code, ''))
                have.add(en)
            # keys another file has and this one lacks (a line someone added to one file only): untranslated here
            extra = [k for k in master if k not in have]
            if extra:
                add += ['', '# ---- lines the other files have (to translate) ----'] + [k + ' = ' for k in extra]
            if add:
                body = text if text.endswith(nl) else text + nl
                open(os.path.join(LANG, code + '.txt'), 'w', encoding='utf-8', newline='').write(body + nl.join(add) + nl)
                texts[code] = body + nl.join(add) + nl
        with open(os.path.join(HERE, 'english.txt'), 'w', encoding='utf-8', newline='') as f:
            f.write('# GTA VI-Inspired HUD - the English master: every line the HUD looks up in scripts\\Hud\\Lang\\<code>.txt.\r\n')
            f.write('# Written by tools\\lang\\lang_sync.py. To start a language, copy this to <code>.txt and fill in after " = ".\r\n')
            for k in master:
                f.write(k + ' = \r\n')

    print('master: %d lines' % len(master))
    for code in sorted(texts):
        kv = dict(keys_of(texts[code]))
        done = sum(1 for k in master if kv.get(k))
        empty = sum(1 for k in master if k in kv and not kv[k])
        missing = sum(1 for k in master if k not in kv)
        print('%-8s translated %4d   English for now %4d   not in the file %4d' % (code, done, empty, missing))


if __name__ == '__main__':
    main()
