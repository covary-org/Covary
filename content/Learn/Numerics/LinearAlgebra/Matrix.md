# Matrices

A matrix is a rectangular arrangement of numbers into rows and columns. We write a matrix with square brackets, for example:
$$
A = \begin{bmatrix}
1 & 2 & 3 \\
4 & 5 & 6
\end{bmatrix}
$$

It can be thought of as a table of numbers, or as a list of [vectors](Vector.md) (one for each row or column).

## Matrix Dimensions

The dimensions of a matrix tell us its size: they are 2 numbers - the number of rows, and the number of columns. For example, the matrix above has 2 rows and 3 columns, so we say it is a 2 by 3 matrix, or $2 \times 3$. Remember its dimensions by counting the **rows first**, then the columns.

## Matrix Indexes and Elements

The elements of a matrix are just the numbers it contains. We refer to them by their row and column indexes.

$$ 
B = \begin{bmatrix}
1 & 2 & 3 \\
4 & 5 & 6 \\
7 & 8 & 9
\end{bmatrix}
$$

If we want the number 5 from $B$, we can see it is in the middle row, and middle column, which in this case is 2 down and 2 across. We write this as $B_{2,2} = 5$. The first index is the row, and the second is the column. If we want to get the number 8, we can see it is in the bottom row, and middle column, which is 3 down and 2 across. We write this as $B_{3,2} = 8$.

If instead, we want to refer to an entire row, we can write $B_{2,*} = [4,5,6]$, which means the second row, and all columns. If we want to refer to an entire column, we can write $B_{*,3} = [3,6,9]$, which means all rows, and the third column. Here are both on $B$, and where they cross is $B_{2,3} = 6$:

```csharp hidden
Show(LinearAlgebraPictures.RowAndColumn(), "The matrix B with its second row and third column coloured. They cross at 6");
```

## Matrix Operations

### Matrix Addition and Subtraction

Adding two matrices together is done by adding their corresponding elements. For example, if we have two matrices $A$ and $B$ of the same dimensions, we can add them together to get a new matrix $C$:

$$
A = \begin{bmatrix}
1 & 2 \\
3 & 4
\end{bmatrix}, \quad
B = \begin{bmatrix}
5 & 6 \\
7 & 8
\end{bmatrix}, \quad
C = A + B = \begin{bmatrix}
1 + 5 & 2 + 6 \\
3 + 7 & 4 + 8
\end{bmatrix} = \begin{bmatrix}6 & 8 \\
10 & 12
\end{bmatrix}
$$

Addition requires that the two matrices have the same dimensions otherwise it does not make sense to add them together.
Subtracting two matrices is done in the same way, by subtracting their corresponding elements.

$$
A = C - B = \begin{bmatrix}6 - 5 & 8 - 6 \\
10 - 7 & 12 - 8
\end{bmatrix} = \begin{bmatrix}1 & 2 \\
3 & 4
\end{bmatrix}
$$

### Matrix Multiplication

Matrices can be multiplied together, but the rules are a bit different than for addition and subtraction. To multiply two matrices together, the number of columns in the first matrix must equal the number of rows in the second matrix. The resulting matrix will have the same number of rows as the first matrix and the same number of columns as the second matrix.

Each element of the result is a [dot product](Vector.md#the-dot-product): a **row** of the first matrix with a **column** of the second. For the top left element, take the first row and the first column:

```csharp hidden
Show(LinearAlgebraPictures.Multiplying(), "The first row of one matrix and the first column of the other give 58, the top left number of the result");
```

$$
\textcolor{#2f45b8}{1} \times \textcolor{#b04c06}{7} + \textcolor{#2f45b8}{2} \times \textcolor{#b04c06}{9} + \textcolor{#2f45b8}{3} \times \textcolor{#b04c06}{11} = \textcolor{#128066}{58}
$$

The other three work in the same way. For example, the 64 is the first row with the second column: $1 \times 8 + 2 \times 10 + 3 \times 12 = 64$.

To see whether two matrices can be multiplied, write their dimensions side by side. The two in the middle must match, and the two on the outside are the size of the result:

$$
(\textcolor{#2f45b8}{2} \times 3) \; (3 \times \textcolor{#b04c06}{2}) \rightarrow \textcolor{#2f45b8}{2} \times \textcolor{#b04c06}{2}
$$

**The order matters.** With numbers, $2 \times 3$ is the same as $3 \times 2$. With matrices, $AB$ and $BA$ are usually different:

$$
\begin{bmatrix} 1 & 2 \\ 3 & 4 \end{bmatrix} \begin{bmatrix} 0 & 1 \\ 1 & 0 \end{bmatrix} = \begin{bmatrix} 2 & 1 \\ 4 & 3 \end{bmatrix}, \quad
\begin{bmatrix} 0 & 1 \\ 1 & 0 \end{bmatrix} \begin{bmatrix} 1 & 2 \\ 3 & 4 \end{bmatrix} = \begin{bmatrix} 3 & 4 \\ 1 & 2 \end{bmatrix}
$$

### Multiplying a Matrix and a Vector

A vector is a matrix with one column, so the same rule works:

$$
\begin{bmatrix} \textcolor{#2f45b8}{2} & \textcolor{#b04c06}{1} \\ \textcolor{#2f45b8}{0} & \textcolor{#b04c06}{2} \end{bmatrix} \begin{bmatrix} 1 \\ 1 \end{bmatrix} = \begin{bmatrix} 2 \times 1 + 1 \times 1 \\ 0 \times 1 + 2 \times 1 \end{bmatrix} = \begin{bmatrix} 3 \\ 2 \end{bmatrix}
$$

A vector went in, and another came out. So a matrix is also a way to move vectors. This is what the matrix above, called $M$ here, does to a square:

```csharp hidden
Show(LinearAlgebraPictures.MovingASquare(), "The matrix M turns a square into a wider and taller shape that leans to the right");
```

The columns of the matrix say where the two arrows go. The blue arrow, along the bottom of the square, lands on the first column. The orange one, up its side, lands on the second.

### The Transpose

The transpose of a matrix swaps its rows and columns. We write it with a $\top$:

$$
\begin{bmatrix} \textcolor{#2f45b8}{1} & \textcolor{#2f45b8}{2} & \textcolor{#2f45b8}{3} \\ \textcolor{#b04c06}{4} & \textcolor{#b04c06}{5} & \textcolor{#b04c06}{6} \end{bmatrix}^\top = \begin{bmatrix} \textcolor{#2f45b8}{1} & \textcolor{#b04c06}{4} \\ \textcolor{#2f45b8}{2} & \textcolor{#b04c06}{5} \\ \textcolor{#2f45b8}{3} & \textcolor{#b04c06}{6} \end{bmatrix}
$$

### The Identity Matrix

The identity matrix $I$ has 1 on the diagonal, and 0 everywhere else. Multiplying by it changes nothing, like multiplying a number by 1:

$$
\begin{bmatrix} 1 & 0 \\ 0 & 1 \end{bmatrix} \begin{bmatrix} 5 & 6 \\ 7 & 8 \end{bmatrix} = \begin{bmatrix} 5 & 6 \\ 7 & 8 \end{bmatrix}
$$

## In Covary

Give [`Matrix`](https://covary.org/library/numerics/linear-algebra/matrix/) its rows:

```csharp
using Covary.Numerics.LinearAlgebra;

var a = Matrix<double>.From([[1, 2, 3], [4, 5, 6]]);
var b = Matrix<double>.From([[7, 8], [9, 10], [11, 12]]);

Show($"{a.Rows} by {a.Columns}");
Show($"a * b =\n{a * b}");
Show($"Transpose of a:\n{a.Transpose()}");
Show($"Row 2, column 3 of a: {a[1, 2]}");
```

```fsharp
open Covary.Numerics.LinearAlgebra

let aRows = [| [| 1.0; 2.0; 3.0 |]; [| 4.0; 5.0; 6.0 |] |]
let bRows = [| [| 7.0; 8.0 |]; [| 9.0; 10.0 |]; [| 11.0; 12.0 |] |]
let a = Matrix<double>.From(aRows)
let b = Matrix<double>.From(bRows)

Show $"{a.Rows} by {a.Columns}"
Show $"a * b =\n{a * b}"
Show $"Transpose of a:\n{a.Transpose()}"
Show $"Row 2, column 3 of a: {a[1, 2]}"
```

In code we count from 0, so $A_{2,3}$ is `a[1, 2]`.
