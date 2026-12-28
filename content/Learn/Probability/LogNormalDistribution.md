# Log-normal distribution

A positive random variable $X$ is log-normal if its logarithm is [normally distributed](NormalDistribution.md):

$$
\ln X \sim \mathcal{N}(\mu, \sigma^2)
$$

Equivalently, $X = e^Y$ for a normal variable $Y$. Incomes, the sizes of particles and the lengths of comments online are often roughly log-normal.

## The density

$$
f(x) = \frac{1}{x \sigma \sqrt{2\pi}} \exp\left( -\frac{(\ln x - \mu)^2}{2 \sigma^2} \right), \qquad x > 0
$$

This is the normal density of $\ln x$, with an extra $1/x$ because taking logarithms stretches the axis near 0 and compresses it further out.

```csharp hidden beside
using Covary.Numerics.Distributions;

var sigma = Slider("σ", from: 0.2, to: 1.2, step: 0.1, start: 0.6);
Show(DistributionPictures.MedianAndMean(sigma), "A skewed density, whose mean is to the right of its median");
```

This is $\mu = 0$. For a small $\sigma$ the curve is nearly symmetric. As $\sigma$ grows it becomes strongly skewed, with a long tail to the right.

The parameters $\mu$ and $\sigma$ are the mean and standard deviation of $\ln X$. Those of $X$ are below.

## Median, mean and variance

Half of the values of $\ln X$ are below $\mu$, so half of the values of $X$ are below $e^\mu$. The median is therefore $e^\mu$, but the mean is larger:

$$
\begin{aligned}
\mathbb{E}[X] &= e^{\mu + \sigma^2 / 2} \\
\text{Var}(X) &= \left(e^{\sigma^2} - 1\right) e^{2\mu + \sigma^2}
\end{aligned}
$$

The long tail pulls the mean up and leaves the median alone. In the chart, the median stays at 1 while the mean moves right. This is why incomes are usually summarised by their median.

## Where it comes from

The [central limit theorem](NormalDistribution.md#the-central-limit-theorem) says that a sum of many independent terms is close to normal. A logarithm turns a product into a sum:

$$
\ln(R_1 R_2 \cdots R_n) = \ln R_1 + \ln R_2 + \dots + \ln R_n
$$

So a product of many independent positive factors is close to log-normal. That fits quantities that grow by a random percentage at each step, such as the size of a population, or a share price in simple models of the stock market.

## In Covary

[`LogNormal`](https://covary.org/library/numerics/distributions/log-normal/) takes the normal distribution of the logarithm, so it's clear which mean and standard deviation are meant:

```csharp
using Covary.Numerics.Distributions;

var log = Normal.FromStandardDeviation(
    mean: 0, standardDeviation: 0.5);
var size = new LogNormal(log);

Show($"Median: {size.Quantile(0.5):F3}");
Show($"Mean: {size.Mean:F3}");
Show($"Above 2: {size.ProbabilityAbove(2):F3}");
```

```fsharp
open Covary.Numerics.Distributions

let log =
    Normal.FromStandardDeviation(
        mean = 0.0, standardDeviation = 0.5)
let size = LogNormal log

Show $"Median: {size.Quantile 0.5:F3}"
Show $"Mean: {size.Mean:F3}"
Show $"Above 2: {size.ProbabilityAbove 2.0:F3}"
```
