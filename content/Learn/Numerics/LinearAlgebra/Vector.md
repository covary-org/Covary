# Vectors

A vector is a list of numbers in order. We write one as a column, inside square brackets:

$$
\mathbf{v} = \begin{bmatrix} 4 \\ 3 \end{bmatrix}
$$

A vector has only one column, or only one row. A [matrix](Matrix.md) can have many of both.

If a vector has two numbers, we can draw it as an arrow. The first number says how far to go along, and the second how far to go up:

```csharp hidden
Show(LinearAlgebraPictures.OneVector(), "The vector v as an arrow that goes 4 along and 3 up");
```

A vector can hold more numbers than we can draw, such as the prices of 100 houses. The rules below stay the same.

## Elements

The numbers in a vector are its elements. We count them from the top, so here $v_1 = 4$ and $v_2 = 3$. This vector has 2 elements.

## Adding vectors

To add two vectors, add the elements that are in the same place. Both vectors need the same number of elements.

$$
\textcolor{#2f45b8}{\begin{bmatrix} 4 \\ 3 \end{bmatrix}} + \textcolor{#b04c06}{\begin{bmatrix} 2 \\ -1 \end{bmatrix}} = \begin{bmatrix} 4 + 2 \\ 3 - 1 \end{bmatrix} = \textcolor{#128066}{\begin{bmatrix} 6 \\ 2 \end{bmatrix}}
$$

With arrows, follow the first one, and then start the second one where the first one ended:

```csharp hidden
Show(LinearAlgebraPictures.Adding(), "The arrow w starts at the end of v, and v + w goes straight from the start to the end");
```

Subtracting works in the same way, with a minus instead of a plus.

## Multiplying by a number

To multiply a vector by a number, multiply every element by it:

$$
0.5 \begin{bmatrix} 4 \\ 3 \end{bmatrix} = \begin{bmatrix} 2 \\ 1.5 \end{bmatrix}
$$

The arrow gets longer or shorter. If the number is negative, it also points the other way:

```csharp hidden
Show(LinearAlgebraPictures.Scaling(), "The vector v, half of it, and v times -1, which points the other way");
```

## The length of a vector

The arrow is the long side of a triangle with a right angle, so Pythagoras' theorem gives its length. It is also called the *norm*, and is written $\|\mathbf{v}\|$:

$$
\|\mathbf{v}\| = \sqrt{4^2 + 3^2} = \sqrt{25} = 5
$$

## The dot product

To take the dot product of two vectors, multiply the elements that are in the same place, and add up the results. The answer is one number, and not a vector:

$$
\textcolor{#2f45b8}{\begin{bmatrix} 4 \\ 3 \end{bmatrix}} \cdot \textcolor{#b04c06}{\begin{bmatrix} 2 \\ -1 \end{bmatrix}} = \textcolor{#2f45b8}{4} \times \textcolor{#b04c06}{2} + \textcolor{#2f45b8}{3} \times \textcolor{#b04c06}{(-1)} = 5
$$

Its sign says whether the two arrows point in a similar way. At a right angle, it is 0:

```csharp hidden
Show(LinearAlgebraPictures.DotProducts(), "The dot product is positive for arrows that point in a similar way, 0 at a right angle, and negative if they point apart");
```

## In Covary

[`Vector`](https://covary.org/library/numerics/linear-algebra/vector/) does all of this:

```csharp
using Covary.Numerics.LinearAlgebra;

var v = Vector<double>.From([4, 3]);
var w = Vector<double>.From([2, -1]);

Show($"v + w = {v + w}");
Show($"0.5 v = {0.5 * v}");
Show($"Length of v: {v.Norm}");
Show($"Dot product: {v.Dot(w)}");
Show($"First element: {v[0]}");
```

```fsharp
open Covary.Numerics.LinearAlgebra

let first, second = [| 4.0; 3.0 |], [| 2.0; -1.0 |]
let v = Vector<double>.From(first)
let w = Vector<double>.From(second)

Show $"v + w = {v + w}"
Show $"0.5 v = {0.5 * v}"
Show $"Length of v: {VectorOperations.get_Norm v}"
Show $"Dot product: {v.Dot w}"
Show $"First element: {v[0]}"
```

In code we count from 0, so $v_1$ is `v[0]`.

Next: [matrices](Matrix.md).
