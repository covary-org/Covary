"""Writes the files beside it, which Letters.cs reads, from the fonts Inter and JetBrains Mono. It has been run, and the
package does not need it. To run it again, with other letters or a newer font:

    pip install fonttools
    python3 make_letters.py regular Inter-Regular.otf
    python3 make_letters.py bold Inter-Bold.otf
    python3 make_letters.py code JetBrainsMono-Regular.otf
"""

import sys
import unicodedata
from collections import defaultdict
from pathlib import Path

from fontTools.pens.recordingPen import RecordingPen
from fontTools.ttLib import TTFont

# whatever the font has in these ranges
RANGES = [
    (0x0020, 0x007E), (0x00A0, 0x017F), (0x0192, 0x0192), (0x0218, 0x021B), (0x1E9E, 0x1E9E),  # Latin
    (0x02C6, 0x02DD),  # accents that stand alone
    (0x037F, 0x03FF),  # Greek
    (0x0400, 0x045F), (0x0462, 0x0463), (0x046A, 0x046B), (0x0472, 0x0475), (0x0490, 0x0491),  # Cyrillic
    (0x2000, 0x2044),  # spaces, dashes and quotes
    (0x2070, 0x209F),  # raised and lowered digits
    (0x20A0, 0x20CF),  # currency
    (0x2100, 0x215F),  # signs that look like letters, and fractions
    (0x2190, 0x21FF), (0x27F0, 0x27FF),  # arrows
    (0x2200, 0x22FF),  # mathematics
    (0x2500, 0x257F),  # lines for boxes and trees, which only the font for code has
    (0x25A0, 0x27BF),  # shapes, stars and ticks
]

# accents that go on the letter before them, and codes that nobody sees
LEFT_OUT = ("Mn", "Cf", "Zl", "Zp")

DIGITS = "0123456789"


def main(name, path):
    font = TTFont(path)
    glyphs = font.getBestCmap()
    letters = [chr(code) for first, last in RANGES for code in range(first, last + 1)
               if code in glyphs and unicodedata.category(chr(code)) not in LEFT_OUT]

    # the digits of a table all have one width, so a number that counts does not shake
    glyph_of = {letter: glyphs[ord(letter)] for letter in letters}
    for digit in DIGITS:
        if glyph_of[digit] + ".tf" in font["hmtx"].metrics:
            glyph_of[digit] += ".tf"

    notice = [
        f"# From {font['name'].getDebugName(4)} {font['name'].getDebugName(5).split(';')[0]}, by make_letters.py",
        "# " + copyright_of(font),
        "# Licensed under the SIL Open Font License, Version 1.1: https://openfontlicense.org",
    ]
    write(f"{name}.txt", [
        *notice,
        "# the code of a letter, how far to move on, and its outline: closed lines with ; between them, each from a",
        "# first point on in steps with , between them. A step is the next point, or two control points and the next",
        *(f"{ord(letter):04X} {font['hmtx'][glyph][0]} {outline(font, glyph)}".rstrip()
          for letter, glyph in glyph_of.items()),
    ])
    rules = kerning(font, glyph_of)
    if rules:
        write(f"{name}-kerning.txt", [
            *notice,
            "# how much further to move on, if one of the first letters is followed by one of the second",
            *(f"{shift} {first} {second}" for shift, first, second in rules),
        ])


def copyright_of(font):
    notice = font["name"].getDebugName(0)

    return notice if "https" in notice else notice + " (https://github.com/rsms/inter)"


def outline(font, glyph):
    pen = RecordingPen()
    font.getGlyphSet()[glyph].draw(pen)

    lines = []
    for step, points in pen.value:
        if step == "moveTo":
            lines.append([])
        if step != "closePath":
            lines[-1].append(" ".join(f"{x} {y}" for x, y in points))

    return ";".join(",".join(line) for line in lines)


def kerning(font, glyph_of):
    """Groups letters that behave alike. Digits and spaces keep their full width."""
    letters = [letter for letter in glyph_of if letter not in DIGITS and not letter.isspace()]
    shifts = read_shifts(font, [glyph_of[letter] for letter in letters])

    seconds = defaultdict(str)
    for first in letters:
        for second in letters:
            shift = shifts.get((glyph_of[first], glyph_of[second]), 0)
            if shift != 0:
                seconds[first, shift] += second

    firsts = defaultdict(str)
    for (first, shift), second in seconds.items():
        firsts[shift, second] += first

    return [(shift, first, second) for (shift, second), first in firsts.items()]


def read_shifts(font, glyphs):
    if "GPOS" not in font:
        return {}
    table = font["GPOS"].table
    lookups = {i for feature in table.FeatureList.FeatureRecord if feature.FeatureTag == "kern"
               for i in feature.Feature.LookupListIndex}

    shifts = defaultdict(int)
    for i in sorted(lookups):
        # within a lookup, only the first subtable that has the pair counts
        found = {}
        for subtable in table.LookupList.Lookup[i].SubTable:
            subtable = getattr(subtable, "ExtSubTable", subtable)
            for pair, value in read_pairs(subtable, glyphs):
                found.setdefault(pair, value.XAdvance if value and hasattr(value, "XAdvance") else 0)
        for pair, shift in found.items():
            shifts[pair] += shift

    return shifts


def read_pairs(subtable, glyphs):
    if subtable.Format == 1:
        for first, pairs in zip(subtable.Coverage.glyphs, subtable.PairSet):
            for record in pairs.PairValueRecord:
                yield (first, record.SecondGlyph), record.Value1
        return

    covered = set(subtable.Coverage.glyphs)
    for first in glyphs:
        if first in covered:
            row = subtable.Class1Record[subtable.ClassDef1.classDefs.get(first, 0)].Class2Record
            for second in glyphs:
                yield (first, second), row[subtable.ClassDef2.classDefs.get(second, 0)].Value1


def write(name, lines):
    Path(__file__).with_name(name).write_text("\n".join(lines) + "\n", encoding="utf-8")


main(*sys.argv[1:])
