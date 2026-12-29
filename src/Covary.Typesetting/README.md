# Covary.Typesetting

Typesets TeX maths for .NET 10 and 11. You give it a formula, and it gives you the outline of each letter and bar, and where it goes. Drawing them is up to you.

```csharp
using Covary.Typesetting;

var formula = new Formula(@"x = \frac{-b \pm \sqrt{b^2 - 4ac}}{2a}");

Console.WriteLine($"{formula.Width:F3} em wide"); // 9.029 em wide
Console.WriteLine(formula.Marks.Count);           // 16
```

All lengths are in em, the size of the letters. x starts at 0, and y is 0 on the baseline and goes upwards.

A formula as SVG, at 40 pixels to the em:

```csharp
using System.Text;
using Covary.Typesetting;

var formula = new Formula(@"\int_{-\infty}^{\infty} e^{-x^2} \, dx = \sqrt{\pi}");

var path = new StringBuilder();
foreach (var mark in formula.Marks)
{
    string At((double X, double Y) point) => FormattableString.Invariant(
        $"{40 * (mark.X + mark.Size * point.X):F2} {40 * (formula.Height - mark.Y - mark.Size * point.Y):F2}");

    foreach (var line in mark.Outline)
    {
        path.Append($"M{At(line[0].From)}");
        foreach (var curve in line) path.Append($"C{At(curve.Control1)} {At(curve.Control2)} {At(curve.To)}");
        path.Append('Z');
    }
}

var (width, height) = ((int)(40 * formula.Width) + 1, (int)(40 * (formula.Height + formula.Depth)) + 1);
File.WriteAllText("integral.svg",
    $"""<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}"><path d="{path}"/></svg>""");
```

A part of a formula is found by its TeX:

```csharp
using Covary.Typesetting;

var formula = new Formula("x^2 + 6x + 9 = 7 + 9");

var nines = formula.Find("9");
Console.WriteLine(nines.Count);                    // 2
Console.WriteLine($"{nines[1].Marks[0].X:F3} em"); // 8.112 em
```

It has to be a whole part, so 6 is not found in 16. Spaces make no difference, and neither do braces around one thing.

| To write | Use |
| --- | --- |
| Fractions and roots | `\frac` `\dfrac` `\tfrac` `\cfrac` `\binom` `\sqrt[3]{x}` |
| Scripts and primes | `x_1^2` `f'` `\overset` `\underset` `\substack` `\limits` `\nolimits` |
| Sums, integrals and limits | `\sum` `\prod` `\int` `\iint` `\oint` `\bigcup` `\lim` `\max` `\sin` `\operatorname` |
| Brackets | `\left( \middle\| \right)` `\big` `\Big` `\bigg` `\Bigg` `\lfloor` `\lceil` `\langle` `\lvert` |
| Matrices and tables | `matrix` `pmatrix` `bmatrix` `Bmatrix` `vmatrix` `Vmatrix` `smallmatrix` `array` |
| Several lines | `aligned` `split` `gathered` `cases` |
| Accents and lines | `\hat` `\bar` `\vec` `\dot` `\tilde` `\widehat` `\overline` `\underline` `\overbrace` `\underbrace` `\overrightarrow` `\boxed` |
| Alphabets | `\mathbf` `\boldsymbol` `\mathbb` `\mathcal` `\mathfrak` `\mathsf` `\mathrm` `\text` `\textbf` |
| Space and size | `\,` `\:` `\;` `\!` `\quad` `\hspace{1em}` `\phantom` `\displaystyle` `\textstyle` |

There are also the Greek letters and about 250 signs, such as `\le`, `\in` and `\Rightarrow`. Anything else is a `FormatException` that names the command and its place. It has no `\newcommand`, `\color`, `\cancel` or `\xrightarrow` yet.

The letters are those of [Latin Modern Math](https://www.gust.org.pl/projects/e-foundry/lm-math), by B. Jackowski, P. Strzelczyk and P. Pianowski, under the GUST Font License. The space between upright letters is from [Latin Modern Roman](https://www.gust.org.pl/projects/e-foundry/latin-modern), by B. Jackowski and J. M. Nowacki, under the same license. The package has a changed form of both, a list of outlines and not a font, so please ask us about it and not them.
