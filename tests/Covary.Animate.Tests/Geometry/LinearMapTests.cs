using Covary.Animate.Geometry;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Animate.Tests.Geometry;

public class LinearMapTests
{
    // the columns are (2, 1) and (1, 3), and the determinant is 6 - 1
    private readonly LinearMap _map = LinearMap.From(Matrix<double>.From([[2, 1], [1, 3]]), "matrix");

    [Fact]
    public void Map_WhenGivenAPoint_AddsUpTheColumns()
    {
        Assert.Equal((4, 7), _map.Map((1, 2)));
        Assert.Equal(5, _map.Determinant);
        Near.Equal(new double[,] { { 2, 1 }, { 1, 3 } }, _map.ToMatrix());
    }

    [Fact]
    public void MapBack_WhenGivenAnImage_FindsThePoint() => Assert.Equal((1, 2), _map.MapBack((4, 7)));

    [Fact]
    public void After_WhenGivenAnother_IsTheMatrixProduct()
    {
        var quarterTurn = new LinearMap((0, 1), (-1, 0));

        Assert.Equal(new LinearMap((1, 3), (-2, -1)), _map.After(quarterTurn));
    }

    [Fact]
    public void Lerp_WhenHalfway_IsTheMeanOfTheColumns() =>
        Assert.Equal(new LinearMap((1.5, 0.5), (0.5, 2)), LinearMap.Lerp(LinearMap.Identity, _map, 0.5));
}
