using Covary.Typesetting.Reading;

namespace Covary.Typesetting.Tests.Reading;

public class TexReaderTests
{
    [Fact]
    public void Read_WhenFraction_IsATreeThatKnowsItsPlaces()
    {
        const string Tex = @"1 + \frac{x^2}{10}";

        var row = TexReader.Read(Tex);

        var fraction = Assert.IsType<Fraction>(row[2]);
        Assert.Equal(@"\frac{x^2}{10}", Tex[fraction.Start..fraction.End]);

        var power = Assert.IsType<Scripts>(Assert.Single(fraction.Numerator));
        Assert.Equal("x^2", Tex[power.Start..power.End]);
        Assert.Equal("x", Tex[power.Nucleus.Start..power.Nucleus.End]);

        var ten = Assert.IsType<Number>(Assert.Single(fraction.Denominator));
        Assert.Equal("10", Tex[ten.Start..ten.End]);
    }

    [Theory]
    [InlineData(@"\frac12", @"\frac{1}{2}")] // an argument without braces is one digit
    [InlineData("x^12", "x^1 2")]
    [InlineData(@"\sqrt x", @"\sqrt{x}")]
    [InlineData("a_n^2", "a^2_n")]
    [InlineData("f'^2", "f'{}^2", false)] // the prime and the 2 are in one superscript
    [InlineData("\u03b1 \u2264 \u211d", @"\alpha \le \mathbb{R}")] // typed characters, as their commands
    [InlineData(@"\not\in", @"\notin")]
    [InlineData(@"\begin{matrix} a \\* b \end{matrix}", @"\begin{matrix} a \\ b \end{matrix}")]
    [InlineData(@"\bm{x}", @"\boldsymbol{x}")]
    [InlineData(@"\left< x \right>", @"\left\langle x \right\rangle")]
    [InlineData(@"\text{a  b}", "\\text{a\nb}")]
    [InlineData("x +\t\n y", "x+y")]
    [InlineData(@"\frac{a}{b}", @"\dfrac{a}{b}", false)] // what looks different is not the same
    [InlineData(@"\frac{a}{b}", @"\cfrac{a}{b}", false)]
    [InlineData(@"\binom{a}{b}", @"\tbinom{a}{b}", false)]
    [InlineData(@"\hat{x}", @"\bar{x}", false)]
    [InlineData(@"\hat{x}", @"\widehat{x}", false)]
    [InlineData(@"\overline{x}", @"\underline{x}", false)]
    [InlineData(@"\sum_i", @"\sum\nolimits_i", false)]
    [InlineData(@"\left( x \right)", @"\left[ x \right]", false)]
    [InlineData(@"\big( x", @"\Big( x", false)]
    [InlineData(@"\begin{matrix} a & b \end{matrix}", @"\begin{matrix} a b \end{matrix}", false)]
    [InlineData(@"\begin{matrix} a \\ b \end{matrix}", @"\begin{matrix} a & b \end{matrix}", false)]
    [InlineData(@"\begin{array}{l} a \end{array}", @"\begin{array}{r} a \end{array}", false)]
    public void Read_WhenWrittenInAnotherWay_IsTheSame(string tex, string other, bool same = true) =>
        Assert.Equal(same, Node.Spell(TexReader.Read(tex)) == Node.Spell(TexReader.Read(other)));

    [Theory]
    [InlineData("x", 0x1D465)] // italic
    [InlineData("h", 0x210E)] // whose place among the italic letters is empty
    [InlineData(@"\mathrm{x}", 'x')]
    [InlineData(@"\mathbf{x}", 0x1D431)]
    [InlineData(@"\boldsymbol{x}", 0x1D499)]
    [InlineData(@"\mathbb{R}", 0x211D)]
    [InlineData(@"\mathcal{N}", 0x1D4A9)]
    [InlineData(@"\mathcal{L}", 0x2112)]
    [InlineData(@"\mathfrak{g}", 0x1D524)]
    [InlineData(@"\mathsf{T}", 0x1D5B3)]
    [InlineData(@"\alpha", 0x1D6FC)]
    [InlineData(@"\omega", 0x1D714)]
    [InlineData(@"\partial", 0x1D715)]
    [InlineData(@"\epsilon", 0x1D716)]
    [InlineData(@"\varpi", 0x1D71B)]
    [InlineData(@"\boldsymbol{\mu}", 0x1D741)]
    [InlineData(@"\boldsymbol{\Sigma}", 0x1D6BA)]
    [InlineData(@"\mathbf{\nabla}", 0x1D6C1)]
    [InlineData(@"\Gamma", 0x393)] // capitals are upright
    [InlineData(@"\mathbf{1}", 0x1D7CF)]
    [InlineData(@"\dots", 0x2026)]
    [InlineData("-", 0x2212)] // a minus, and not a hyphen
    public void Read_GivesEachLetterTheCharacterOfItsAlphabet(string tex, int character) =>
        Assert.Equal(character, new Formula(tex).Marks.Single().Character!.Value.Value);

    [Fact]
    public void Commands_AllMakeSomethingToDraw()
    {
        Assert.InRange(SymbolTable.Commands.Count(), 200, 400);
        foreach (var command in SymbolTable.Commands) Assert.Single(new Formula($@"\{command}").Marks);
    }
}
