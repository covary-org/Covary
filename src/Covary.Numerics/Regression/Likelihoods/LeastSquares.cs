using System.Numerics.Tensors;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Numerics.Regression.Likelihoods;

/// <summary>The question which x brings $Ax$ closest to b, for the rows A and the target b.</summary>
internal sealed record LeastSquares(Matrix<double> Rows, Vector<double> Target)
{
    /// <summary>
    /// The same question about these rows and more of them together, in one more row than A has columns.
    /// </summary>
    public LeastSquares And(LeastSquares more)
    {
        // put all rows of [A, b] on top of each other, and split that into Q * R. The columns of Q are orthonormal, so
        // Q keeps lengths, and
        //   |A * x - b| = |[A, b] * [x; -1]| = |Q * R * [x; -1]| = |R * [x; -1]|
        // so the triangle R asks the same as all the rows. A long A never has to be in memory at once
        var width = Rows.Columns + 1;
        var columns = Matrix<double>.Create(width, Rows.Rows + more.Rows.Rows, (j, i) =>
            i < Rows.Rows ? Entry(this, i, j) : Entry(more, i - Rows.Rows, j));

        // modified Gram-Schmidt, as in Qr. Q may lose a little of its right angles here, but R does not suffer from it
        var r = new Matrix<double>(width, width);
        for (var k = 0; k < width; k++)
        {
            var direction = columns.WritableRow(k);
            r[k, k] = TensorPrimitives.Norm(direction);
            if (r[k, k] == 0) continue; // these rows say nothing new about this column

            Entries.Divide(direction, r[k, k], direction);
            for (var j = k + 1; j < width; j++)
            {
                var column = columns.WritableRow(j);
                r[k, j] = TensorPrimitives.Dot(direction, column);
                Entries.MultiplyAdd(direction, -r[k, j], column, column);
            }
        }

        return new LeastSquares(Matrix<double>.Create(width, width - 1, (i, j) => r[i, j]), r.Column(width - 1));

        static double Entry(LeastSquares part, int i, int j) =>
            j < part.Rows.Columns ? part.Rows[i, j] : part.Target[i];
    }
}
