namespace Covary.Typesetting.Tests.Reading;

/// <summary>Whatever cannot be drawn is an error that names it and says where it is.</summary>
public class TexReaderErrorTests
{
    [Theory]
    [InlineData(@"x + \foo", @"\foo is not a command", 4)]
    [InlineData(@"\sinx", @"\sinx is not a command", 0)]
    [InlineData(@"\begin{align} a &= b \end{align}", @"Use \begin{aligned}", 0)]
    [InlineData(@"\begin{tabular} a \end{tabular}", "tabular is not an environment", 0)]
    [InlineData(@"x \", "Nothing follows this backslash", 2)]
    [InlineData(@"\frac{1}", @"argument of \frac is missing", 8)]
    [InlineData(@"\sqrt", @"argument of \sqrt is missing", 5)]
    [InlineData(@"\begin{matrix} \hat & b \end{matrix}", @"argument of \hat is missing", 20)]
    [InlineData("x^", "argument of ^ is missing", 2)]
    [InlineData("x_^2", "argument of _ is missing", 2)]
    [InlineData("{a + b", "This { is never closed", 0)]
    [InlineData(@"\frac{a}{b", "This { is never closed", 8)]
    [InlineData(@"\text{if", "This { is never closed", 5)]
    [InlineData(@"\sqrt[3{x}", "This [ is never closed", 5)]
    [InlineData("a}", "} closes a brace that was never opened", 1)]
    [InlineData("a & b", @"& can only be inside a table", 2)]
    [InlineData(@"a \\ b", @"starts a new line", 2)]
    [InlineData("x^2^3", "second superscript", 3)]
    [InlineData("x_1_2", "second subscript", 3)]
    [InlineData("x^2'", "second superscript", 3)]
    [InlineData("f''''", "There are 4 primes", 1)]
    [InlineData(@"\left( x", @"This \left has no \right", 0)]
    [InlineData(@"x \right)", @"\right has no \left", 2)]
    [InlineData(@"\left x \right)", @"x is not a bracket that \left can take", 6)]
    [InlineData(@"\big.", @"\big needs a bracket", 4)]
    [InlineData(@"\begin{matrix} a", @"has no \end{matrix}", 0)]
    [InlineData(@"\begin{matrix} a \end{pmatrix}", @"does not end \begin{matrix}", 17)]
    [InlineData(@"\begin{cases} a & b & c \end{cases}", "This & begins column 3, and cases ends at 2", 20)]
    [InlineData(@"\begin{split} a & b & c \end{split}", "and split ends at 2", 20)]
    [InlineData(@"\begin{gathered} a & b \end{gathered}", "and gathered ends at 1", 19)]
    [InlineData(@"\begin{array}{p} a \end{array}", "The columns of an array are l, c and r", 13)]
    [InlineData(@"\begin{matrix} \hline a \end{matrix}", @"\hline can only be inside \begin{array}", 15)]
    [InlineData(@"x\limits^2", @"\limits can only follow an operator", 1)]
    [InlineData(@"\limits_x", @"\limits can only follow an operator", 0)]
    [InlineData(@"\not x", @"There is no sign for \notx", 5)]
    [InlineData(@"\mathcal{x}", @"There is no x for \mathcal", 9)]
    [InlineData(@"\boldsymbol{x + y}", @"There is no + for \boldsymbol", 14)]
    [InlineData(@"\textbf{yes, no}", @"There is no bold , for \textbf", 11)]
    [InlineData("caf\u00e9", @"Put words in \text{...}", 3)]
    [InlineData("\u65e5", "The font has no glyph for \u65e5 (U+65E5)", 0)]
    [InlineData("$x$", "$ is not needed around a formula", 0)]
    [InlineData("50%", @"Write \% for the sign %", 2)]
    [InlineData("\\text{\U0001F600}", "The font has no glyph for \U0001F600", 6)]
    [InlineData(@"\text{\alpha}", @"\alpha cannot be in \text", 6)]
    [InlineData(@"\text{if $x}", "} is not expected between dollars", 11)]
    [InlineData(@"\hspace{1}", "\"1\" is not a length", 8)]
    [InlineData(@"\hspace{1e9em}", "is not a length", 8)]
    [InlineData(@"\hspace{101em}", "more than 100 em", 8)]
    [InlineData(@"\hspace{NaNem}", "is not a length", 8)] // which .NET takes for a number
    [InlineData(@"\begin{matrix} a \\[Infinityem] b \end{matrix}", "more than 100 em", 20)]
    [InlineData("\\left\ud835\udc65 x \\right)", "\ud835\udc65 is not a bracket", 5)] // both halves of an italic x
    public void Read_WhenSomethingIsWrong_NamesItAndItsPlace(string tex, string message, int place)
    {
        var error = Assert.Throws<FormatException>(() => new Formula(tex));

        Assert.Contains(message, error.Message);
        Assert.Contains($"at index {place} of", error.Message);
    }

    [Fact]
    public void Read_WhenACharacterIsCutInHalf_SaysSo()
    {
        // characters after U+FFFF, such as an italic x, are two chars in a string
        var tex = "x + " + "\ud835\udc65"[0];

        var error = Assert.Throws<FormatException>(() => new Formula(tex));
        Assert.Contains("U+D835 is half of a character, at index 4", error.Message);
        Assert.Throws<FormatException>(() => new Formula($@"\text{{{tex}}}"));
    }

    [Fact]
    public void Read_WhenTheFormulaIsLong_ShowsOnlyThePartAroundTheMistake()
    {
        var tex = string.Join(" + ", Enumerable.Repeat("x", 1000)) + @" + \foo";

        var error = Assert.Throws<FormatException>(() => new Formula(tex));

        Assert.InRange(error.Message.Length, 50, 200);
        Assert.Contains(@"x + \foo", error.Message);
    }

    [Theory]
    [InlineData(@"\")]
    [InlineData(@"\begin{")]
    [InlineData(@"\hspace{")]
    [InlineData(@"\begin{array}{")]
    public void Read_WhenANameIsLong_ShowsOnlyTheStartOfIt(string start)
    {
        var error = Assert.Throws<FormatException>(() => new Formula(start + new string('a', 100_000) + "}"));

        Assert.InRange(error.Message.Length, 200, 400);
        Assert.Contains("aaa..., at index", error.Message);
    }

    [Theory]
    [InlineData("{", "}")]
    [InlineData(@"\sqrt{", "}")]
    [InlineData(@"\sqrt ", "")]
    [InlineData("x^{", "}")]
    [InlineData(@"\frac{1}{", "}")]
    [InlineData(@"\left( ", @" \right)")]
    [InlineData(@"\begin{matrix} ", @" \end{matrix}")]
    [InlineData(@"\text{$", "$}")]
    public void Read_WhenNested_Takes50LevelsAndNoMore(string open, string close)
    {
        string Nest(int depth) => string.Concat(Enumerable.Repeat(open, depth)) + "x"
            + string.Concat(Enumerable.Repeat(close, depth));

        Assert.NotEmpty(new Formula(Nest(50)).Marks);

        var error = Assert.Throws<FormatException>(() => new Formula(Nest(51)));
        Assert.Contains("More than 50 things are nested", error.Message);
        Assert.Throws<FormatException>(() => new Formula(Nest(100_000)));
    }
}
