using Covary.Typesetting.Layout;
using Covary.Typesetting.Reading;

namespace Covary.Typesetting.Tests.Layout;

public class SpacingTests
{
    [Theory] // from the table on page 170 of The TeXbook, where the last column is without brackets
    [InlineData(AtomClass.Ordinary, AtomClass.Ordinary, 0, true)]
    [InlineData(AtomClass.Ordinary, AtomClass.Operator, 3, true)]
    [InlineData(AtomClass.Ordinary, AtomClass.Binary, 4, false)]
    [InlineData(AtomClass.Ordinary, AtomClass.Relation, 5, false)]
    [InlineData(AtomClass.Operator, AtomClass.Opening, 0, true)]
    [InlineData(AtomClass.Relation, AtomClass.Relation, 0, true)]
    [InlineData(AtomClass.Closing, AtomClass.Opening, 0, true)]
    [InlineData(AtomClass.Punctuation, AtomClass.Ordinary, 3, false)]
    [InlineData(AtomClass.Inner, AtomClass.Operator, 3, true)]
    [InlineData(AtomClass.Inner, AtomClass.Ordinary, 3, false)]
    public void Between_IsTheSpaceOfTheTeXbook(object left, object right, int mu, bool isAlsoInScripts)
    {
        var (first, second) = ((AtomClass)left, (AtomClass)right);

        Assert.Equal(mu / 18.0, Spacing.Between(first, second, isScript: false), 12);
        Assert.Equal(isAlsoInScripts ? mu / 18.0 : 0, Spacing.Between(first, second, isScript: true), 12);
    }

    [Theory]
    [InlineData("a + b", AtomClass.Binary)]
    [InlineData("a + = b", AtomClass.Ordinary)] // nothing on its right
    [InlineData("a + ) b", AtomClass.Ordinary)]
    [InlineData("a +", AtomClass.Ordinary)]
    [InlineData(", + b", AtomClass.Ordinary)]
    public void Classify_WhenAnOperationLacksASide_MakesItOrdinary(string tex, object expected) =>
        Assert.Equal((AtomClass)expected, Spacing.Classify(TexReader.Read(tex))[1]);
}
