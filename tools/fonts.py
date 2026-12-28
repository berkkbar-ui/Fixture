"""Cuts the typefaces of the game from two families under the SIL Open Font License. Inter speaks for the game: Title for its name and that of a page,
Name for names and headings, Body for what is read, Figures for scores and clocks. Archivo is only what is printed on shirts and boards.

    python tools/fonts.py [NAME ...]          needs fonttools

Writes godot/fonts/{Print,Title,Name,Body,Figures}.ttf, Archivo-OFL.txt and Inter-OFL.txt. In Figures all digits are equally wide, so that a running clock stands still.
"""
import io
import sys
import urllib.request
from pathlib import Path
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

FONTS = Path(__file__).resolve().parents[1] / "godot" / "fonts"
SOURCE = "https://raw.githubusercontent.com/google/fonts/d50d12f162efc7bde4ce60f64b03949c56c9f317/ofl/"
ARCHIVO, INTER = "archivo/Archivo%5Bwdth,wght%5D.ttf", "inter/Inter%5Bopsz,wght%5D.ttf"
# Inter is drawn tighter and finer for large sizes: opsz is the size in points it is meant for, 14 to 32.
CUTS = dict(Print=(ARCHIVO, dict(wdth=70, wght=700)), Title=(INTER, dict(opsz=32, wght=650)), Name=(INTER, dict(opsz=24, wght=600)),
            Body=(INTER, dict(opsz=14, wght=450)), Figures=(INTER, dict(opsz=28, wght=600)))


def read(name):
    return urllib.request.urlopen(SOURCE + name).read()


def cut(name):
    family, axes = CUTS[name]
    font = instancer.instantiateVariableFont(TTFont(io.BytesIO(read(family))), axes)
    if name == "Figures":
        table = font["GSUB"].table
        lookups = {i for r in table.FeatureList.FeatureRecord if r.FeatureTag == "tnum" for i in r.Feature.LookupListIndex}
        swap = {a: b for i in lookups for s in table.LookupList.Lookup[i].SubTable for a, b in getattr(s, "ExtSubTable", s).mapping.items()}
        for cmap in font["cmap"].tables:
            if cmap.isUnicode():
                cmap.cmap = {code: swap.get(glyph, glyph) if 48 <= code < 58 else glyph for code, glyph in cmap.cmap.items()}
    options = subset.Options(layout_features=["kern", "mark", "ccmp", "locl"], name_IDs=[0, 1, 2, 3, 4, 5, 6, 13, 14], hinting=False)
    keep = subset.Subsetter(options)
    keep.populate(unicodes=[*range(0x20, 0x180), 0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2026, 0x2032, 0x2212, 0x00D7])
    keep.subset(font)
    for record in font["name"].names:
        if record.nameID in (1, 4, 6):
            record.string = f"Fixture{name}"
    font.save(FONTS / f"{name}.ttf")


if __name__ == "__main__":
    for name in sys.argv[1:] or CUTS:
        cut(name)
    (FONTS / "Archivo-OFL.txt").write_bytes(read("archivo/OFL.txt"))
    (FONTS / "Inter-OFL.txt").write_bytes(read("inter/OFL.txt"))
