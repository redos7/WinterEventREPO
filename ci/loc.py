#!/usr/bin/env python3
"""Starlight Cabaret interface strings (2.29).

  ci/loc.py scan  Mod/Foo.cs ...   list Cyrillic string literals not yet inside L.T/L.F/L.N/L.W (player text to translate)
  ci/loc.py wrap  Mod/Foo.cs ...   wrap plain Cyrillic literals in L.T(...) (skips logs, comments, const, case labels, // loc:keep)
  ci/loc.py merge Mod/Lang/src/*.txt   merge translation sources into Mod/Lang/strings.json (ids kept stable)
  ci/loc.py check                   completeness: every L.* text in the table with ru+en, no Cyrillic in en, same {n} placeholders,
                                    same rich-text tags, plural forms 3|2, no untranslated Cyrillic literal left in Mod/*.cs
                                    (except log lines, comments and lines marked // loc:keep). Exit 1 on any problem.

Translation source format (Mod/Lang/src/<area>.txt), escapes as in C# ("\\n", "\\\""):
  = <Russian, exactly as the literal in the code>
  > <English>
  @ <explicit id>        (optional line before "=": for L.Id texts, e.g. room.telegraph.title)
"""
import hashlib, json, os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MOD = os.path.join(ROOT, "Mod")
TABLE = os.path.join(MOD, "Lang", "strings.json")
CYR = re.compile("[\u0400-\u04FF]")
LIT = re.compile(r'(?<![@$\w])"((?:[^"\\\n]|\\.)*)"')
LOGLINE = re.compile(r'Debug\.Log|Logger\.Log|LogInfo|LogWarning|LogError|\bLog\(|\bNote\(|\bTrace\(|Console\.Write|Probe\(|QUEST NOTE')
CALL = re.compile(r'\bL\.(T|F|N|W)\(\s*"((?:[^"\\\n]|\\.)*)"')
ID_CALL = re.compile(r'\bL\.Id\(\s*"((?:[^"\\\n]|\\.)*)"')


def unescape(s):
    out, i = [], 0
    while i < len(s):
        c = s[i]
        if c == "\\" and i + 1 < len(s):
            n = s[i + 1]
            if n == "n": out.append("\n")
            elif n == "t": out.append("\t")
            elif n == "r": out.append("\r")
            elif n == "0": out.append("\0")
            elif n == "u": out.append(chr(int(s[i + 2:i + 6], 16))); i += 4
            else: out.append(n)
            i += 2
        else:
            out.append(c); i += 1
    return "".join(out)


def code_part(line):
    """The line without a trailing // comment (outside string literals)."""
    i, q = 0, False
    while i < len(line):
        c = line[i]
        if q:
            if c == "\\": i += 2; continue
            if c == '"': q = False
        else:
            if c == '"': q = True
            elif line.startswith("//", i): return line[:i]
        i += 1
    return line


def skip_line(code):
    s = code.strip()
    return (not s or s.startswith("//") or s.startswith("*") or s.startswith("///") or LOGLINE.search(code)
            or re.match(r'(internal |public |private )?(static )?const\b', s) or re.search(r'\bconst\s+string\b', code)
            or s.startswith("[") and "Description" in s)


def cs_files(args):
    if args: return args
    out = []
    for d, _, fs in os.walk(MOD):
        if "/obj" in d or "/bin" in d: continue
        out += [os.path.join(d, f) for f in fs if f.endswith(".cs")]
    return sorted(out)


def residual(path):
    """Cyrillic literals outside L.* calls on lines that are player text."""
    res = []
    in_block = False
    for no, line in enumerate(open(path, encoding="utf-8"), 1):
        if "/*" in line and "*/" not in line: in_block = True
        if in_block:
            if "*/" in line: in_block = False
            continue
        if "loc:keep" in line: continue
        code = code_part(line)
        if skip_line(code): continue
        covered = set()
        for m in CALL.finditer(code): covered.add(m.start(2) - 1)
        for m in ID_CALL.finditer(code): covered.add(m.start(1) - 1)
        for m in LIT.finditer(code):
            if m.start() in covered: continue
            if NOWRAP_BEFORE.search(code[:m.start()]) or NOWRAP_AFTER.match(code[m.end():]): continue
            if CYR.search(m.group(1)): res.append((no, m.group(1), code.strip()))
    return res


def scan(files):
    total = 0
    for f in files:
        r = residual(f)
        total += len(r)
        if r: print("## %s %d" % (os.path.relpath(f, ROOT), len(r)))
        seen = set()
        for no, lit, ctx in r:
            if no in seen: continue
            seen.add(no); print("%5d %s" % (no, ctx[:300]))
    print("TOTAL", total)


def wrap(files):
    for f in files:
        lines = open(f, encoding="utf-8").read().split("\n")
        n = 0
        for i, line in enumerate(lines):
            if "loc:keep" in line: continue
            code = code_part(line)
            if skip_line(code): continue
            covered = set(m.start(2) - 1 for m in CALL.finditer(code)) | set(m.start(1) - 1 for m in ID_CALL.finditer(code))
            out, last = [], 0
            for m in LIT.finditer(code):
                if m.start() in covered or not CYR.search(m.group(1)): continue
                if NOWRAP_BEFORE.search(code[:m.start()]) or NOWRAP_AFTER.match(code[m.end():]): continue
                out.append(code[last:m.start()]); out.append("L.T(" + m.group(0) + ")"); last = m.end(); n += 1
            if out:
                out.append(code[last:]); lines[i] = "".join(out) + line[len(code):]
        open(f, "w", encoding="utf-8").write("\n".join(lines))
        print("%s: %d wrapped" % (os.path.relpath(f, ROOT), n))


def load_table():
    if not os.path.exists(TABLE): return {"strings": {}}
    return json.load(open(TABLE, encoding="utf-8"))


def code_texts():
    out = set()
    for f in cs_files([]):
        for m in CALL.finditer(open(f, encoding="utf-8").read()): out.add(unescape(m.group(2)))
    return out


def merge(srcs):
    global CODE_TEXTS, CODE_STRIPPED
    CODE_TEXTS = code_texts(); CODE_STRIPPED = {}
    for c in CODE_TEXTS: CODE_STRIPPED.setdefault(c.strip(), c)
    t = load_table(); st = t["strings"]
    by_ru = {v["ru"]: k for k, v in st.items() if not k.startswith(("room.", "hunt.", "spot.", "reason."))}
    added = changed = 0
    for src in srcs:
        area = os.path.splitext(os.path.basename(src))[0].lower()
        ru = en = ident = None
        def flush():
            nonlocal added, changed
            if ru is None: return
            if en is None: sys.exit("%s: no English for %r" % (src, ru[:60]))
            r, e = unescape(ru), unescape(en)
            if r not in CODE_TEXTS and r.strip() in CODE_STRIPPED:
                c = CODE_STRIPPED[r.strip()]
                lead, trail = c[:len(c) - len(c.lstrip())], c[len(c.rstrip()):]
                r, e = c, lead + e.strip() + trail
            key = ident or by_ru.get(r) or "%s.%s" % (area, hashlib.sha1(r.encode()).hexdigest()[:8])
            if key in st and st[key]["en"] != e: changed += 1
            elif key not in st: added += 1
            st[key] = {"ru": r, "en": e}
            if not ident: by_ru[r] = key
        for raw in open(src, encoding="utf-8"):
            line = raw.rstrip("\n")
            if line.startswith("@ "): flush(); ru = en = None; ident = line[2:].strip()
            elif line.startswith("= "):
                if ru is not None: flush(); ident = None
                ru, en = line[2:], None
            elif line.startswith("> "): en = line[2:]; flush(); ru = en = ident = None
    t["strings"] = dict(sorted(st.items()))
    os.makedirs(os.path.dirname(TABLE), exist_ok=True)
    with open(TABLE, "w", encoding="utf-8") as fh: json.dump(t, fh, ensure_ascii=False, indent=1); fh.write("\n")
    print("table: %d entries (+%d, %d changed)" % (len(st), added, changed))


NOWRAP_BEFORE = re.compile(r'(GameObject\(|\.name\s*[!=]?=+\s*|StartsWith\(|Find\(|[!=]=\s*|case\s+)$')
NOWRAP_AFTER = re.compile(r'\s*[!=]=')
TAG = re.compile(r"</?[a-z]+(?:=[^>]*)?>")
PH = re.compile(r"\{\d+(?::[^}]*)?\}")


def check():
    st = load_table()["strings"]
    problems = []
    rus = {}
    for k, v in st.items():
        ru, en = v.get("ru"), v.get("en")
        if not ru or en is None or (not en.strip() and ru.strip()): problems.append("empty: " + k); continue
        if CYR.search(en): problems.append("Cyrillic in en: %s %r" % (k, en[:60]))
        if sorted(PH.findall(ru)) != sorted(PH.findall(en)): problems.append("placeholders differ: %s" % k)
        if sorted(t.split("=")[0] for t in TAG.findall(ru)) != sorted(t.split("=")[0] for t in TAG.findall(en)):
            problems.append("rich-text tags differ: %s %r" % (k, en[:60]))
        if "|" in ru and ru.count("|") == 2 and en.count("|") not in (1, 2): problems.append("plural forms: " + k)
        rus[ru] = k
    used = set(); missing = []; resid = []
    for f in cs_files([]):
        txt = open(f, encoding="utf-8").read()
        for m in CALL.finditer(txt):
            r = unescape(m.group(2)); used.add(r)
            if CYR.search(r) and r not in rus: missing.append("%s: %r" % (os.path.basename(f), r[:70]))
        for m in ID_CALL.finditer(txt):
            pass
        resid += ["%s:%d %s" % (os.path.basename(f), no, lit[:70]) for no, lit, _ in residual(f)]
    for x in missing: problems.append("not in table: " + x)
    for x in resid: problems.append("untranslated literal: " + x)
    unused = [k for k, v in st.items() if v["ru"] not in used and "." in k and not k.startswith(("room.", "hunt.", "spot.", "reason.", "place.", "sign."))]
    print("strings: %d entries, %d used by code, %d unused, %d problems" % (len(st), len(used & set(rus)), len(unused), len(problems)))
    for p in problems[:60]: print("  " + p)
    if len(problems) > 60: print("  … %d more" % (len(problems) - 60))
    return 1 if problems else 0


if __name__ == "__main__":
    cmd, args = (sys.argv[1] if len(sys.argv) > 1 else "check"), sys.argv[2:]
    if cmd == "scan": scan(cs_files(args))
    elif cmd == "wrap": wrap(args)
    elif cmd == "merge": merge(args)
    elif cmd == "check": sys.exit(check())
    else: sys.exit(__doc__)
