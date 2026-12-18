#!/usr/bin/env python3
"""Build the landing's web fonts from the mod's OFL fonts (Mod/FestiveFonts/).

Subsets to Latin + Cyrillic + the few symbols the page uses and writes WOFF2. A subset is a Modified Version under the
SIL OFL 1.1 and every source family has a Reserved Font Name, so the family names in the 'name' table are replaced with
our own ("Estate Display", "Estate Caps", "Estate Script"); copyright and licence records are kept. Licences: fonts/OFL.txt.

Needs fonttools + brotli (pip install fonttools brotli). Run from the repo root:
    python3 ServerHost/web/tools/make-fonts.py
"""
from pathlib import Path
from fontTools import subset
from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parents[3]
SRC = ROOT / 'Mod' / 'FestiveFonts'
OUT = ROOT / 'ServerHost' / 'web' / 'assets' / 'fonts'
UNICODES = ('U+0020-007E,U+00A0-00FF,U+0401,U+0410-044F,U+0451,U+2013-2014,U+2018-201E,U+2022,U+2026,'
            'U+2116,U+2190-2193,U+2605,U+2744')
FONTS = [('YesevaOne-Regular.ttf', 'EstateDisplay', 'Estate Display', 'Regular'),
         ('PlayfairDisplaySC-Bold.ttf', 'EstateCaps', 'Estate Caps', 'Bold'),
         ('MarckScript-Regular.ttf', 'EstateScript', 'Estate Script', 'Regular')]


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for src, stem, family, style in FONTS:
        opts = subset.Options()
        opts.flavor = 'woff2'
        opts.layout_features = ['kern', 'liga']
        opts.hinting = False
        opts.desubroutinize = True
        font = subset.load_font(str(SRC / src), opts)
        sub = subset.Subsetter(opts)
        sub.populate(unicodes=subset.parse_unicodes(UNICODES))
        sub.subset(font)
        names = font['name']
        for rec in list(names.names):
            if rec.nameID in (1, 16):
                names.setName(family, 1 if rec.nameID == 1 else 16, rec.platformID, rec.platEncID, rec.langID)
            elif rec.nameID in (4,):
                names.setName(f'{family} {style}', 4, rec.platformID, rec.platEncID, rec.langID)
            elif rec.nameID in (6,):
                names.setName(f'{stem}-{style}', 6, rec.platformID, rec.platEncID, rec.langID)
            elif rec.nameID in (3,):
                names.setName(f'{stem}-{style}; subset of {src} for the Starlight Cabaret landing', 3,
                              rec.platformID, rec.platEncID, rec.langID)
        if 'FFTM' in font:
            del font['FFTM']
        out = OUT / f'{stem}.woff2'
        subset.save_font(font, str(out), opts)
        print(out.name, out.stat().st_size)


if __name__ == '__main__':
    main()
