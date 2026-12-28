# Gamma distribution

A gamma distribution describes a positive quantity, and is most easily understood as the wait for several events instead of one. It has two parameters, the shape $\alpha$ and the rate $\beta$:

$$
X \sim \text{Gamma}(\alpha, \beta)
$$

If events happen at a constant rate $\beta$, the wait for the first one is [exponential](ExponentialDistribution.md), and the wait for the $\alpha$-th one is the sum of $\alpha$ independent exponential waits. That sum follows a gamma distribution.

## The density

$$
f(x) = \frac{\beta^\alpha}{\Gamma(\alpha)} x^{\alpha - 1} e^{-\beta x}, \qquad x > 0
$$

```csharp hidden beside
using Covary.Numerics.Distributions;

var shape = Slider("Shape α", from: 1, to: 8, step: 0.5, start: 3);
var rate = Slider("Rate β", from: 0.5, to: 2, step: 0.25, start: 0.5);
Show(DistributionPictures.Density(new Gamma(shape, rate), 0, 20, top: 0.6), "The density of a gamma distribution, with a line at its mean");
```

The shape changes the form of the curve. At $\alpha = 1$ it's an exponential distribution, and above 1 it has a peak away from 0. The rate only stretches or squeezes it along the axis.

The shape doesn't have to be a whole number. The gamma function $\Gamma$ extends the factorial to the numbers in between, with $\Gamma(n) = (n - 1)!$ for whole $n$. Here it's the constant that makes the total area 1.

## Mean and variance

$$
\mathbb{E}[X] = \frac{\alpha}{\beta}, \qquad \text{Var}(X) = \frac{\alpha}{\beta^2}
$$

For a whole number $\alpha$ these come straight from the sum. Each exponential wait has mean $1 / \beta$ and variance $1 / \beta^2$, and there are $\alpha$ of them.

```csharp hidden beside
Show(DistributionPictures.WaitsForSeveralEvents(), "Four gamma densities, for the wait until the 1st, 2nd, 5th and 10th event. They get wider and more symmetric");
```

These are the waits for the 1st, 2nd, 5th and 10th event at a rate of one per minute. The curve moves right and spreads out. It also becomes more symmetric, as the [central limit theorem](NormalDistribution.md#the-central-limit-theorem) says a sum should.

## The chi-squared distribution

The *chi-squared distribution* with $k$ degrees of freedom is the distribution of a sum of squares, $Z_1^2 + \dots + Z_k^2$, where the $Z_i$ are independent standard normal variables. It's a gamma distribution too, with $\alpha = k / 2$ and $\beta = 1 / 2$. It appears in tests of variances and of how well a model fits.

## In Covary

[`Gamma`](https://covary.org/library/numerics/distributions/gamma/) takes the shape and the rate, and [`ChiSquared`](https://covary.org/library/numerics/distributions/chi-squared/) takes the degrees of freedom:

```csharp
using Covary.Numerics.Distributions;

var wait = new Gamma(shape: 3, rate: 0.5);
var squares = new ChiSquared(4);

Show($"Mean: {wait.Mean:F1}");
Show($"More than 10: {wait.ProbabilityAbove(10):F3}");
Show($"95% of chi-squared: {squares.Quantile(0.95):F2}");
```

```fsharp
open Covary.Numerics.Distributions

let wait = Gamma(shape = 3.0, rate = 0.5)
let squares = ChiSquared 4.0

Show $"Mean: {wait.Mean:F1}"
Show $"More than 10: {wait.ProbabilityAbove 10.0:F3}"
Show $"95%% of chi-squared: {squares.Quantile 0.95:F2}"
```

Other software may take the scale $1 / \beta$ in place of the rate.
