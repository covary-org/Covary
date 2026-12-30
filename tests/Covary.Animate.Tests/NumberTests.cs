using System.Globalization;
using System.Reflection;

namespace Covary.Animate.Tests;

public class NumberTests
{
    private readonly Scene _scene = new();
    private readonly Number _x;

    public NumberTests() => _x = _scene.Number(2);

    [Fact]
    public void To_WhenItIsPlayed_GoesThroughTheValuesInBetween()
    {
        _scene.Play(_x.To(10).Over(4).With(Easing.Linear));

        Assert.Equal(10, _x.Value);
        foreach (var (time, value) in new[] { (0.0, 2.0), (1, 4), (2, 6), (3.5, 9), (4, 10) })
            Assert.Equal(value, _scene.At(time, () => _x.Value));

        // half of the way at half of the time, and exactly there at the end
        _scene.Play(_x.To(0.1));
        Assert.Equal(5.05, _scene.At(4.5, () => _x.Value), 1e-12);
        Assert.Equal(0.1, _x.Value);
    }

    [Fact]
    public void Value_WhenItIsSet_JumpsThere()
    {
        _scene.Wait();
        _x.Value = -3;
        _scene.Wait();

        Assert.Equal((2, -3, -3), (_scene.At(0.999, () => _x.Value), _scene.At(1, () => _x.Value), _x.Value));
    }

    [Fact]
    public void Double_WhereOneIsNeeded_IsTheValueOfThatMoment()
    {
        double before = _x;
        var same = _x;
        _x.Value = 5;

        Assert.Equal((2, 5), (before, same.Value));
        Assert.Equal(26, _x * _x + 1);
        Assert.Equal(Math.Sqrt(5), Math.Sqrt(_x));
        Assert.Throws<ArgumentNullException>(() => (double)(Number)null!);
    }

    [Fact]
    public void ToString_InAnyFormat_WritesItAsADouble()
    {
        _x.Value = 1234.5;

        Assert.Equal(1234.5.ToString(), _x.ToString());
        Assert.Equal("1234.50", string.Create(CultureInfo.InvariantCulture, $"{_x:F2}"));
        Assert.Equal("1234,50", _x.ToString("F2", CultureInfo.GetCultureInfo("de-DE")));
    }

    [Fact]
    public void To_WhenItIsOnItsWayAlready_NamesBothTimes()
    {
        _scene.Start(_x.To(3).Over(2));
        _scene.Wait();

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(_x.To(4)));
        Assert.Contains("Number.Value already changes from 0 s to 2 s", error.Message);
        Assert.Throws<InvalidOperationException>(() => _x.Value = 4);

        // another one can change meanwhile, and this one afterwards
        _scene.Play(_scene.Number(0).To(1));
        _scene.Play(_x.To(4));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Number_WhenItIsNotFinite_Throws(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.Number(value));
        Assert.Throws<ArgumentOutOfRangeException>(() => _x.To(value));
        Assert.Throws<ArgumentOutOfRangeException>(() => _x.Value = value);

        _x.Value = double.MaxValue;
        _x.Value = -1e-300;
    }

    [Fact]
    public void Equality_OfTwoNumbers_DoesNotCompileAndWithADoubleItDoes()
    {
        foreach (var name in new[] { "op_Equality", "op_Inequality" })
        {
            var refusal = typeof(Number).GetMethod(name)!.GetCustomAttribute<ObsoleteAttribute>()!;
            Assert.True(refusal.IsError);
            Assert.Contains("Write a.Value == b.Value", refusal.Message);
        }

        _x.Value = 1;
        var y = _scene.Number(1);
        Assert.True(_x == 1 && 1.0 == _x && _x != 2 && _x.Value == y.Value && _x == y.Value);
        Assert.True(_x is not null && _x.Equals(_x) && !_x.Equals(y));
    }

    [Fact]
    public void To_WhenItIsNeverPlayed_IsMissedByThePicture()
    {
        _x.To(3);

        Assert.Contains(
            "Number.To was made and never played",
            Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(0)).Message);
    }
}
