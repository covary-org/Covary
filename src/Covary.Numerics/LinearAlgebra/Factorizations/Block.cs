using System.Numerics;

namespace Covary.Numerics.LinearAlgebra.Factorizations;

/// <summary>Neighbouring rows and columns of a matrix, not copied, so writing to them changes the matrix.</summary>
internal readonly struct Block<T>(Matrix<T> matrix, Range rows, Range columns) where T : INumberBase<T>
{
    private readonly (int Offset, int Length) _rows = rows.GetOffsetAndLength(matrix.Rows);
    private readonly (int Offset, int Length) _columns = columns.GetOffsetAndLength(matrix.Columns);

    public int Rows => _rows.Length;

    public int Columns => _columns.Length;

    public Span<T> Row(int row)
    {
        // a row past the end of the block can still be inside the matrix, which would not notice
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)row, (uint)Rows);

        return matrix.WritableRow(_rows.Offset + row).Slice(_columns.Offset, _columns.Length);
    }
}
