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

        // no system lets anybody read a folder as if it were a file, and .NET says that this is not allowed
        Assert.False(new SourceFile(Path.GetTempPath()).HasChanged);
    }

    [Fact]
    public void HasChanged_WhileAnEditorHasTheFileOpen_StillReadsIt()
    {
        // on Windows whoever opens a file has to say what others may do with it
        using var editor = new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        var script = new SourceFile(_path);

        editor.Write("var x = 2;"u8);
        editor.Flush();

        Assert.True(script.HasChanged);
    }
}
