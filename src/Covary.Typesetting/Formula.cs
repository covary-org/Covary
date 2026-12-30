using Covary.Typesetting.Layout;
using Covary.Typesetting.Reading;

namespace Covary.Typesetting;

/// <summary>
/// A formula written in TeX, laid out as TeX sets it on a line of its own. It has the outline of each glyph and bar,
/// and where each of them goes.
/// </summary>
/// <remarks>
/// Lengths are in em, which is the size of the letters: at 20 pixels to the em, a width of 3 is 60 pixels. The formula
/// starts at x = 0, and y is 0 on the baseline and goes upwards. The glyphs are those of Latin Modern Math.
/// <para>It knows the commands that A-level and university maths needs most, and reads no packages or macros.</para>
/// </remarks>
public sealed class Formula
{
    private readonly IReadOnlyList<Node> _row;

    /// <param name="tex">The formula, without dollars around it, such as <c>\frac{a}{b}</c>.</param>
    /// <exception cref="FormatException">
    /// There is a command or a character that Covary does not know, an argument or a brace is missing, more than 30
    /// things are nested, or a bracket would be longer than 1000 em. The message has the place.
    /// </exception>
    public Formula(string tex)
    {
        ArgumentNullException.ThrowIfNull(tex);

        Tex = tex;
        _row = TexReader.Read(tex);
        var box = FormulaLayout.SetDisplay(_row);
        (Width, Height, Depth, Marks) = (box.Width, box.Height, box.Depth, box.Marks);
        Terms = [.. _row.Where(node => node.IsDrawn).Select(node => new FormulaPart(this, [node]))];
    }

    /// <summary>The TeX that it was made from.</summary>
    public string Tex { get; }

    /// <summary>How far the next thing on the line is from its start.</summary>
    public double Width { get; }

    /// <summary>How far it goes up from the baseline.</summary>
    public double Height { get; }

    /// <summary>How far it goes down from the baseline.</summary>
    public double Depth { get; }

    /// <summary>All that there is to draw, in the order of the TeX as far as possible.</summary>
    public IReadOnlyList<Mark> Marks { get; }

    /// <summary>
    /// The parts side by side in its outermost row. <c>x^2 + 6x</c> has <c>x^2</c>, <c>+</c>, <c>6</c> and <c>x</c>.
    /// </summary>
    public IReadOnlyList<FormulaPart> Terms { get; }

    /// <summary>
    /// Finds each place where something is written, from left to right as in the TeX. It is empty if there is none.
    /// Spaces and braces that change nothing make no difference, so <c>x^{2}</c> finds <c>x^2</c>.
    /// </summary>
    /// <remarks>
    /// A place is one or more whole neighbours in the same row, also inside a fraction, a root or a script. So 6 is not
    /// found in 16, and <c>a + b</c> is not found in <c>a + b^2</c>.
    /// </remarks>
    /// <param name="tex">What to look for, such as <c>x^2</c>.</param>
    /// <exception cref="FormatException">It is not a formula by itself.</exception>
    /// <exception cref="ArgumentException">There is nothing in it to look for.</exception>
    public IReadOnlyList<FormulaPart> Find(string tex)
    {
        ArgumentNullException.ThrowIfNull(tex);
        var wanted = TexReader.Read(tex).Where(node => node.IsDrawn).Select(node => node.Spelling).ToArray();
        if (wanted.Length == 0) throw new ArgumentException($"There is nothing to look for in \"{tex}\"", nameof(tex));

        var found = new List<FormulaPart>();
        Search(_row);

        return [.. found.OrderBy(part => part.Start).ThenByDescending(part => part.End)];

        void Search(IReadOnlyList<Node> row)
        {
            Node[] drawn = [.. row.Where(node => node.IsDrawn)];
            string[] spellings = [.. drawn.Select(node => node.Spelling)];
            for (var i = 0; i + wanted.Length <= drawn.Length; i++)
            {
                if (spellings.AsSpan(i, wanted.Length).SequenceEqual(wanted))
                    found.Add(new FormulaPart(this, drawn[i..(i + wanted.Length)]));
            }

            foreach (var inner in drawn.SelectMany(node => node.Rows)) Search(inner);
        }
    }
}
