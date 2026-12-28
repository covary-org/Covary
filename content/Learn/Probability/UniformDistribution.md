# Uniform distribution

A uniform distribution gives every possible value the same weight. The *discrete* version covers a finite set of whole numbers, such as the faces of a die, and the *continuous* version covers an interval:

$$
X \sim \text{U}(a, b)
$$

## The density

Between $a$ and $b$ the density is constant. The total area has to be 1 and the width is $b - a$, so

$$
f(x) = \frac{1}{b - a}, \qquad a \le x \le b
$$

```csharp hidden beside
using Covary.Numerics.Distributions;

var a = Slider("a", from: 0, to: 4, step: 0.5, start: 2);
var b = Slider("b", from: 5, to: 10, step: 0.5, start: 8);
Show(DistributionPictures.Density(new Uniform(a, b), 0, 10, top: 1.1), "A flat density between a and b, with a line at its mean");
```

Areas under this density are rectangles. For $c$ and $d$ inside the interval,

$$
P(c \le X \le d) = \frac{d - c}{b - a}
$$

so the probability depends only on the length $d - c$.

## Mean and variance

$$
\mathbb{E}[X] = \frac{a + b}{2}, \qquad \text{Var}(X) = \frac{(b - a)^2}{12}
$$

The mean is the midpoint, by symmetry. The variance depends only on the width.

<details>
<summary>Where does the 12 come from?</summary>

Moving the interval doesn't change the variance, so centre it on 0 and call its width $w$. The mean is then 0, and the variance is

$$
\int_{-w/2}^{w/2} \frac{x^2}{w} \, dx = \frac{1}{w} \cdot \frac{2}{3} \left(\frac{w}{2}\right)^3 = \frac{w^2}{12}
$$

</details>

For $n$ equally likely whole numbers in a row, the variance is $(n^2 - 1) / 12$ instead. A die has $n = 6$, so its mean is 3.5 and its variance is $35/12 \approx 2.92$.

## Making other distributions

Computers generate random numbers that are uniform between 0 and 1, and other distributions can be made from those. If $F$ is the cumulative distribution function we want, and $U \sim \text{U}(0, 1)$, then $F^{-1}(U)$ has exactly that distribution.

```csharp hidden beside
Show(DistributionPictures.InverseTransform(), "Evenly spaced values on the y axis, followed across to the curve and down to the x axis, where they are close together near 0");
```

Each uniform value starts on the vertical axis, goes across to the curve, and then down to $x$. The five here are evenly spaced, but their results are bunched up where the curve is steep, which is where the density is high.

This is called *inverse transform sampling*. The curve is an [exponential distribution](ExponentialDistribution.md).

## In Covary

[`Uniform`](https://covary.org/library/numerics/distributions/uniform/) is the continuous version, and [`DiscreteUniform`](https://covary.org/library/numerics/distributions/discrete-uniform/) is the one for whole numbers, with both ends included:

```csharp
using Covary.Numerics.Distributions;

var wait = new Uniform(min: 0, max: 10);
var die = new DiscreteUniform(min: 1, max: 6);

Show($"More than 7: {wait.ProbabilityAbove(7):F1}");
Show($"Variance of the interval: {wait.Variance:F2}");
Show($"Variance of the die: {die.Variance:F2}");
```

```fsharp
open Covary.Numerics.Distributions

let wait = Uniform(min = 0.0, max = 10.0)
let die = DiscreteUniform(min = 1, max = 6)

Show $"More than 7: {wait.ProbabilityAbove 7.0:F1}"
Show $"Variance of the interval: {wait.Variance:F2}"
Show $"Variance of the die: {die.Variance:F2}"
```
