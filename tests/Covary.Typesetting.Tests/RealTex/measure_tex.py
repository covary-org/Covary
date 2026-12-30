"""Writes measured.txt, with the place of each glyph and bar that real TeX makes of the formulas in formulas.txt. It has
been run, and the tests need no TeX. To run it again, after a formula is added:

    pip install fonttools
    python3 measure_tex.py

It needs LuaLaTeX with the packages amsmath, unicode-math and lm-math, all of which are in TeX Live. The numbers in
measured.txt are from TeX Live 2026, with LuaHBTeX 1.24.
"""

import subprocess
import sys
import tempfile
from pathlib import Path

from fontTools.ttLib import TTFont

FOLDER = Path(__file__).parent

# goes through the boxes that TeX has made, and adds up the widths and shifts on the way to each glyph and rule
WALK = r"""
local EM = 65536 * 10 -- lengths are in units of 1/65536 point, and the letters of the document have 10 points
local HLIST, VLIST, RULE = node.id("hlist"), node.id("vlist"), node.id("rule")
local GLUE, KERN, GLYPH = node.id("glue"), node.id("kern"), node.id("glyph")
local out = io.open("measured.txt", "w")

local function walk(box, x, y)
  local vertical = box.id == VLIST
  if vertical then y = y + box.height end
  for n in node.traverse(box.head) do
    local width, height, depth = n.width or 0, n.height or 0, n.depth or 0
    if n.id == GLYPH then
      local f = font.getfont(n.font)
      out:write(string.format("glyph\t%s\t%d\t%.5f\t%.5f\t%.5f\n", f.filename, f.characters[n.char].index,
        (x + n.xoffset) / EM, (y + n.yoffset) / EM, f.size / EM))
      x = x + width
    elseif n.id == HLIST or n.id == VLIST then
      if vertical then
        walk(n, x + n.shift, y - height)
        y = y - height - depth
      else
        walk(n, x, y - n.shift)
        x = x + width
      end
    elseif n.id == RULE then
      -- a rule without a length of its own is as long as the box that it is in
      if width == -1073741824 then width = box.width end
      if height == -1073741824 then height = box.height end
      if depth == -1073741824 then depth = box.depth end
      local bottom = vertical and y - height - depth or y - depth
      if width > 0 and height + depth > 0 then
        out:write(string.format("bar\t%.5f\t%.5f\t%.5f\t%.5f\n", x / EM, bottom / EM, width / EM, (height + depth) / EM))
      end
      if vertical then y = y - height - depth else x = x + width end
    elseif n.id == GLUE then
      local space = node.effective_glue(n, box)
      if vertical then y = y - space else x = x + space end
    elseif n.id == KERN then
      if vertical then y = y - n.kern else x = x + n.kern end
    end
  end
end

function measure(key)
  local box = tex.box[0]
  out:write(string.format("formula\t%s\t%.5f\t%.5f\t%.5f\n", key, box.width / EM, box.height / EM, box.depth / EM))
  walk(box, 0, 0)
end
"""

DOCUMENT = r"""\documentclass[10pt]{article}
\usepackage{amsmath}
\usepackage{unicode-math}
\setmathfont{latinmodern-math.otf}
\directlua{dofile("walk.lua")}
\begin{document}
FORMULAS
\end{document}
"""


# the size of the brackets of \binom in TeX's own fonts. luaotfload has 2.4 em instead, which is 7 thousandths more than
# the bracket for it in this font, so that TeX would take the next one, of 3 em
SETTINGS = r"\Umathfractiondelsize\displaystyle=23.9pt"


def main(source, target):
    # a formula that this setup of TeX sets in another way on purpose has a third column, with what to give to TeX
    formulas = [line.split("\t") for line in source.read_text(encoding="utf-8").splitlines()
                if line and not line.startswith("#")]
    body = "\n".join(rf'\setbox0=\hbox{{${SETTINGS}\displaystyle {columns[-1]}$}}\directlua{{measure("{columns[0]}")}}'
                     for columns in formulas)

    with tempfile.TemporaryDirectory() as folder:
        folder = Path(folder)
        (folder / "walk.lua").write_text(WALK, encoding="utf-8")
        (folder / "all.tex").write_text(DOCUMENT.replace("FORMULAS", body), encoding="utf-8")
        run = subprocess.run(["lualatex", "-interaction=nonstopmode", "all.tex"], cwd=folder, capture_output=True)
        log = (folder / "all.log").read_text(encoding="utf-8", errors="replace")
        problems = [line for line in log.splitlines() if line.startswith("!") or "Missing character" in line]
        if problems:
            sys.exit("\n".join(problems))
        lines = [line.split("\t") for line in (folder / "measured.txt").read_text(encoding="utf-8").splitlines()]

    fonts = {}
    output = [
        "# What LuaLaTeX makes of the formulas in formulas.txt, by measure_tex.py. Lengths are in em.",
        "# formula: its key, width, height and depth",
        "# glyph: its character, its number in Latin Modern Math or - for one of a text font, x, y and size",
        "# bar: the x and y of its lower left corner, its width and its height",
    ]
    bars = []
    for kind, *values in lines:
        if kind == "bar":
            add_bar(bars, [float(value) for value in values])
            continue
        if kind == "formula":
            output += write_bars(bars)
            bars = []
            output.append(" ".join([kind, *values]))
            continue
        path, index, *place = values
        font = fonts.setdefault(path, TTFont(path))
        number = index if "latinmodern-math" in path else "-"
        output.append(" ".join([kind, character(font, int(index), "bold" in path), number, *place]))
    output += write_bars(bars)

    target.write_text("\n".join(output) + "\n", encoding="utf-8")
    print(len(formulas), "formulas")


def add_bar(bars, new):
    """The array of LaTeX makes a vertical line of one piece in each row, and here they are one bar."""
    for bar in bars:
        (x, y, width, height), (new_x, new_y, new_width, new_height) = bar, new
        if abs(x - new_x) < 1e-4 and abs(width - new_width) < 1e-4 and height > width and new_height > new_width:
            bar[1], bar[3] = new_y, y + height - new_y
            return
    bars.append(new)


def write_bars(bars):
    return [" ".join(["bar", *(f"{value:.5f}" for value in bar)]) for bar in bars]


def character(font, index, is_bold):
    """The code that it stands for. A larger bracket is called parenleft.v3, and a smaller x is called u1D465.st."""
    names = {name: code for code, name in reversed(font.getBestCmap().items())}
    name = font.getGlyphOrder()[index]
    code = names.get(name) or names.get(name.split(".")[0]) or 0
    if is_bold and chr(code).isalpha():
        code += 0x1D400 - ord("A") if chr(code).isupper() else 0x1D41A - ord("a")
    return f"{code:X}"


main(*(Path(path) for path in sys.argv[1:] or [FOLDER / "formulas.txt", FOLDER / "measured.txt"]))
