using System.Numerics;
using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.LinearAlgebra.Factorizations;

namespace Covary.Numerics.Tests.LinearAlgebra.Factorizations;

public class BlockProductTests
{
    // a tile has 4 rows, and 6, 12 or 24 columns by the processor and the type. A strip has at most 256 rows. So these
    // end just before, on and just after every edge
    private static readonly int[] RowCounts = [1, 2, 3, 4, 5];
    private static readonly int[] ColumnCounts = [0, 1, 5, 6, 7, 11, 12, 13, 23, 24, 25];
    private static readonly int[] Depths = [0, 1, 255, 256, 257];

    [Fact]
    public void Add_WhenGivenDoublesOnEverySideOfAnEdge_AgreesWithThreePlainLoops() => CheckEveryEdge<double>();

    [Fact]
    public void Add_WhenGivenFloatsOnEverySideOfAnEdge_AgreesWithThreePlainLoops() => CheckEveryEdge<float>();

    [Fact]
    public void Add_WhenBlocksDoNotFitTogether_Throws()
    {
        var a = Whole(new Matrix<double>(2, 3));
        var b = Whole(new Matrix<double>(3, 4));

        Assert.Throws<ArgumentException>(() => BlockProduct.Add(Whole(new Matrix<double>(3, 4)), 1, a, b));
        Assert.Throws<ArgumentException>(() => BlockProduct.Add(Whole(new Matrix<double>(2, 3)), 1, a, b));
        Assert.Throws<ArgumentException>(() => BlockProduct.Add(Whole(new Matrix<double>(2, 3)), 1, a, a));
    }

    [Fact]
    public void Row_WhenOutsideTheBlockButInsideTheMatrix_Throws()
    {
        var block = new Block<double>(new Matrix<double>(4, 4), 1..3, 1..3);

        Assert.Equal(2, block.Row(1).Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => { block.Row(2); });
        Assert.Throws<ArgumentOutOfRangeException>(() => { block.Row(-1); });
    }

    private static void CheckEveryEdge<T>() where T : INumberBase<T>
    {
        Assert.SkipUnless(BlockProduct.IsSupported<T>(), "Vectors are switched off");

        // whole numbers have no rounding, so the answer is exact. The blocks start at row 1 and column 1
        var random = new Random(1);
        var a = Matrix<T>.Create(RowCounts.Max() + 1, Depths.Max() + 1, (_, _) => T.CreateChecked(random.Next(-9, 10)));
        var b = Matrix<T>.Create(Depths.Max() + 1, ColumnCounts.Max() + 1, (_, _) => T.CreateChecked(random.Next(-9, 10)));

        foreach (var depth in Depths)
        {
            // a smaller product is a corner of the largest, so the plain loops run once
            var product = MultiplyWithPlainLoops(a, b, depth);

            foreach (var rows in RowCounts)
            {
                foreach (var columns in ColumnCounts)
                {
                    // the target starts at 5, inside a border of NaN that must stay
                    var matrix = Matrix<T>.Create(rows + 2, columns + 2, (i, j) =>
                        IsInside(i, rows) && IsInside(j, columns) ? T.CreateChecked(5) : T.Zero / T.Zero);

                    BlockProduct.Add(
                        new Block<T>(matrix, 1..^1, 1..^1),
                        T.CreateChecked(-2),
                        new Block<T>(a, 1..(rows + 1), 1..(depth + 1)),
                        new Block<T>(b, 1..(depth + 1), 1..(columns + 1)));

                    for (var i = 0; i < matrix.Rows; i++)
                    {
                        for (var j = 0; j < matrix.Columns; j++)
                        {
                            var isRight = IsInside(i, rows) && IsInside(j, columns)
                                ? matrix[i, j] == T.CreateChecked(5 - 2 * product[i - 1, j - 1])
                                : T.IsNaN(matrix[i, j]);
                            if (!isRight)
                                Assert.Fail($"{rows} by {depth} by {columns}: entry ({i}, {j}) is {matrix[i, j]}");
                        }
                    }
                }
            }
        }
    }

    private static long[,] MultiplyWithPlainLoops<T>(Matrix<T> a, Matrix<T> b, int depth) where T : INumberBase<T>
    {
        var product = new long[a.Rows - 1, b.Columns - 1];
        for (var i = 0; i < a.Rows - 1; i++)
        {
            for (var j = 0; j < b.Columns - 1; j++)
            {
                for (var k = 0; k < depth; k++)
                {
                    product[i, j] += long.CreateChecked(a[i + 1, k + 1]) * long.CreateChecked(b[k + 1, j + 1]);
                }
            }
        }

        return product;
    }

    private static bool IsInside(int index, int length) => index >= 1 && index <= length;

    private static Block<double> Whole(Matrix<double> matrix) => new(matrix, .., ..);
}
