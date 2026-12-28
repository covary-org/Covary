using Covary.Animate.Preview;

namespace Covary.Animate.Tests.Preview;

public sealed class SourceFileTests : IDisposable
{
    private readonly string _path = Path.GetTempFileName();

    public void Dispose() => File.Delete(_path);

    [Theory]
    [InlineData("var x = 3;\nvar y = 4;", true)]
    [InlineData("var x = 2;", true)]
    [InlineData("var x = 2;\nvar y = 4;", false)]
    [InlineData("// one line\nvar x = 2;\r\n\r\n  var y = 4;  // no\n", true)]
    [InlineData("// one line\nvar x = 2;\r\n\r\n  var y = 4;\n    // another\n", false)]
    public void HasChanged_WhenTheFileIsSaved_IsForCodeAndNotForComments(string text, bool expected)
    {
        File.WriteAllText(_path, "var x = 2;\nvar y = 4;\n");
        var script = new SourceFile(_path);
        Assert.False(script.HasChanged);

        File.WriteAllText(_path, text);
        Assert.Equal(expected, script.HasChanged);

        script.NoteRun();
        Assert.False(script.HasChanged);
    }

    [Fact]
    public void HasChanged_WhenTheFileCannotBeRead_IsFalse()
    {
        File.WriteAllText(_path, "var x = 2;");
        var script = new SourceFile(_path);
        File.Delete(_path);

        Assert.False(script.HasChanged);
        Assert.False(new SourceFile(path: null).HasChanged);
        Assert.False(new SourceFile("/no/such/folder/film.cs").HasChanged);
    }
}
