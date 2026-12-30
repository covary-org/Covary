"""Writes formula-glyphs.txt, which MathFont.cs reads, from two fonts of the Latin Modern family: the outlines and the
measurements of the math font, and the kerning of the letters of the text font. It has been run, and the package does
not need it. To run it again, after a change to symbols.txt or with a newer font:

    pip install fonttools
    python3 make_font_data.py latinmodern-math.otf lmroman10-regular.otf

Both come with TeX Live, and from https://www.gust.org.pl/projects/e-foundry
"""

import sys
from pathlib import Path

from fontTools.pens.boundsPen import BoundsPen
from fontTools.pens.recordingPen import RecordingPen
from fontTools.ttLib import TTFont

FOLDER = Path(__file__).parent

# what somebody can write beside the signs of symbols.txt
RANGES = [
    (0x0021, 0x007E), (0x00C0, 0x00D6), (0x00D8, 0x00F6), (0x00F8, 0x00FF),  # text
    (0x2013, 0x2014), (0x2018, 0x2019), (0x201C, 0x201D),  # dashes and quotes
    (0x2032, 0x2034),  # one to three primes
    (0x0300, 0x0304), (0x0306, 0x0308), (0x030A, 0x030A), (0x030C, 0x030C), (0x20D7, 0x20D7),  # accents
    (0x20DB, 0x20DB),
    (0x20D6, 0x20D6), (0x23DE, 0x23DF),  # what goes over or under several letters
    # Latin letters: bold, italic, bold italic, script capitals, Fraktur, double-struck and sans serif
    (0x1D400, 0x1D4B5), (0x1D504, 0x1D56B), (0x1D5A0, 0x1D5D3),
    (0x2102, 0x2102), (0x210B, 0x210E), (0x2110, 0x2112), (0x2115, 0x2115), (0x2119, 0x211D), (0x2124, 0x2124),
    (0x2128, 0x2128), (0x212C, 0x212D), (0x2130, 0x2131), (0x2133, 0x2133),
    (0x1D6A8, 0x1D755),  # Greek letters: bold, italic and bold italic
    (0x1D7CE, 0x1D7EB),  # digits: bold, double-struck and sans serif
]


def main(math_path, text_path):
    font = TTFont(math_path)
    number = {name: i for i, name in enumerate(font.getGlyphOrder())}
    names = font.getBestCmap()
    glyph_of = {code: names[code] for code in sorted(characters()) if code in names}

    info = font["MATH"].table.MathGlyphInfo
    italics = info.MathItalicsCorrectionInfo
    italic = dict(zip(italics.Coverage.glyphs, italics.ItalicsCorrection))
    accents = info.MathTopAccentAttachment
    accent = dict(zip(accents.TopAccentCoverage.glyphs, accents.TopAccentAttachment))
    small = read_small_shapes(font)

    # each step adds the glyphs that those before it can turn into
    used = dict.fromkeys(glyph_of.values())
    lines = []
    for name in list(used):
        if name in small:
            lines.append(f"small {number[name]} " + " ".join(str(number[shape]) for shape in small[name]))
            used.update(dict.fromkeys(small[name]))

    variants = font["MATH"].table.MathVariants
    for kind, coverage, constructions in [
        ("taller", variants.VertGlyphCoverage, variants.VertGlyphConstruction),
        ("wider", variants.HorizGlyphCoverage, variants.HorizGlyphConstruction),
    ]:
        table = dict(zip(coverage.glyphs, constructions))
        for name in [name for name in used if name in table]:
            sizes = [record.VariantGlyph for record in table[name].MathGlyphVariantRecord]
            if len(sizes) > 1:
                lines.append(f"{kind} {number[name]} " + " ".join(str(number[size]) for size in sizes))
                used.update(dict.fromkeys(sizes))
            if table[name].GlyphAssembly:
                parts = table[name].GlyphAssembly.PartRecords
                lines.append(f"{kind}-parts {number[name]} " + " ".join(
                    f"{number[part.glyph]},{part.StartConnectorLength},{part.EndConnectorLength},{part.FullAdvance},"
                    + ("repeats" if part.PartFlags & 1 else "once") for part in parts))
                used.update(dict.fromkeys(part.glyph for part in parts))

    constants = font["MATH"].table.MathConstants
    output = [
        *notice(font, TTFont(text_path)),
        f"constant MinConnectorOverlap {variants.MinConnectorOverlap}",
        *(f"constant {name} {value if isinstance(value, int) else value.Value}"
          for name, value in vars(constants).items() if isinstance(value, int) or hasattr(value, "Value")),
        *(f"character {code:X} {number[name]}" for code, name in glyph_of.items()),
        *lines,
        *(f"kerning {first} {second} {shift}" for first, second, shift in kerning(text_path)),
        *(describe(font, name, number[name], italic, accent) for name in used),
    ]
    (FOLDER / "formula-glyphs.txt").write_text("\n".join(output) + "\n", encoding="utf-8")
    print(f"{len(glyph_of)} characters, {len(used)} glyphs")


def notice(font, text_font):
    texts = [f"{each['name'].getDebugName(4)} {each['name'].getDebugName(5).split(';')[0]}" for each in (font, text_font)]
    return [
        "# This file is not a font, and is no part of the Latin Modern fonts. It is derived from two of them:",
        f"# {texts[0]} and {texts[1]}.",
        *("# " + each["name"].getDebugName(0).replace("\n", " ") for each in (font, text_font)),
        "# Changed by make_font_data.py: it leaves out most characters, and writes the rest as text. The outlines, the",
        "# measurements and the numbers of the glyphs are as they were. Neither the authors of the fonts nor GUST have",
        "# anything to do with this file, so please send them no questions about it.",
        "# The license is in GUST-FONT-LICENSE.txt and LPPL-1.3c.txt. The original fonts, whole and unchanged, are at",
        "# https://www.gust.org.pl/projects/e-foundry/lm-math and https://www.gust.org.pl/projects/e-foundry/latin-modern",
        "#",
        "# All lengths are in thousandths of an em, and MathFont.cs says what each line is.",
    ]


def characters():
    codes = {code for first, last in RANGES for code in range(first, last + 1)}
    for line in (FOLDER.parent / "Reading" / "symbols.txt").read_text(encoding="utf-8").splitlines():
        if line and not line.startswith("# "):
            codes.add(ord(line[0]))
    return codes


def read_small_shapes(font):
    """The feature ssty has a wider, heavier shape for scripts, and another one for scripts of scripts."""
    table = font["GSUB"].table
    lookups = {i for feature in table.FeatureList.FeatureRecord if feature.FeatureTag == "ssty"
               for i in feature.Feature.LookupListIndex}
    shapes = {}
    for i in lookups:
        for subtable in table.LookupList.Lookup[i].SubTable:
            shapes.update(getattr(subtable, "ExtSubTable", subtable).alternates)
    return shapes


def kerning(path):
    """The pairs of letters without accents, as only those come up in names such as Var."""
    font = TTFont(path)
    names = font.getBestCmap()
    letters = {names[code]: chr(code) for code in range(ord("A"), ord("z") + 1) if chr(code).isalpha()}
    table = font["GPOS"].table
    lookups = {i for feature in table.FeatureList.FeatureRecord if feature.FeatureTag == "kern"
               for i in feature.Feature.LookupListIndex}

    found = {}
    for i in sorted(lookups):
        for subtable in table.LookupList.Lookup[i].SubTable:
            subtable = getattr(subtable, "ExtSubTable", subtable)
            for pair, value in read_pairs(subtable, letters):
                found.setdefault(pair, value.XAdvance if value and hasattr(value, "XAdvance") else 0)
    return [(letters[first], letters[second], shift) for (first, second), shift in sorted(found.items()) if shift]


def read_pairs(subtable, letters):
    if subtable.Format == 1:
        for first, pairs in zip(subtable.Coverage.glyphs, subtable.PairSet):
            for record in pairs.PairValueRecord:
                if first in letters and record.SecondGlyph in letters:
                    yield (first, record.SecondGlyph), record.Value1
        return

    covered = set(subtable.Coverage.glyphs)
    for first in letters:
        if first in covered:
            row = subtable.Class1Record[subtable.ClassDef1.classDefs.get(first, 0)].Class2Record
            for second in letters:
                yield (first, second), row[subtable.ClassDef2.classDefs.get(second, 0)].Value1


def describe(font, name, number, italic, accent):
    """Its number, width, italic correction and place for an accent, its edges, and then its outline."""
    glyphs = font.getGlyphSet()
    bounds = BoundsPen(glyphs)
    glyphs[name].draw(bounds)
    edges = [round(edge) for edge in bounds.bounds or (0, 0, 0, 0)]

    pen = RecordingPen()
    glyphs[name].draw(pen)
    lines = []
    last = (0, 0)
    for step, points in pen.value:
        if step == "moveTo":
            lines.append([])
        if step != "closePath":
            # each point as a step from the one before it, which takes fewer digits
            steps = []
            for x, y in points:
                steps.append(f"{x - last[0]} {y - last[1]}")
                last = (x, y)
            lines[-1].append(" ".join(steps))

    measured = [number, font["hmtx"][name][0], italic[name].Value if name in italic else 0,
                accent[name].Value if name in accent else "-", *edges]
    return ("glyph " + " ".join(map(str, measured)) + " " + ";".join(",".join(line) for line in lines)).rstrip()


main(*sys.argv[1:])
