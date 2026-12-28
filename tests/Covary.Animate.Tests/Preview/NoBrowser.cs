using System.Runtime.CompilerServices;
using Covary.Animate.Preview;

namespace Covary.Animate.Tests.Preview;

/// <summary>A test that gets as far as opening a film in the browser fails instead, and does not wait.</summary>
public class NoBrowser
{
    [ModuleInitializer]
    internal static void Refuse() => Screening.OpenPage = address =>
        throw new NotSupportedException($"A test wants to open {address} in a browser. Test CheckBeforePreview");

    [Fact]
    public void OpenPage_InATest_Throws() =>
        Assert.Throws<NotSupportedException>(() => Screening.OpenPage("http://127.0.0.1:1/"));
}
