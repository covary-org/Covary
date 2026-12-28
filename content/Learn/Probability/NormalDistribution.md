# Normal distribution

A normal distribution (also called a Gaussian distribution, or a bell curve) is a type of [continuous probability distribution](https://en.wikipedia.org/wiki/Continuous_probability_distribution) for a real-valued [random variable](https://en.wikipedia.org/wiki/Random_variable).

It has two parameters, the mean $\textcolor{#b04c06}{\mu}$ and the standard deviation $\textcolor{#2f45b8}{\sigma}$. If a random variable $X$ is normally distributed, we write

$$
X \sim \mathcal{N}(\mu, \sigma^2)
$$

The second parameter in that notation is the *variance*, $\sigma^2$, so $\mathcal{N}(170, 49)$ has a standard deviation of 7 and not 49.

## The density

The curve is the graph of the probability density function:

$$
f(x) = \frac{1}{\textcolor{#2f45b8}{\sigma} \sqrt{2\pi}} \exp\left( -\frac{(x - \textcolor{#b04c06}{\mu})^2}{2 \textcolor{#2f45b8}{\sigma}^2} \right)
$$

```csharp hidden beside
using Covary.Numerics.Distributions;

var mean = Slider("Mean", from: -3, to: 3, step: 0.5, start: 0);
var deviation = Slider("Standard deviation", from: 0.5, to: 3, step: 0.25, start: 1);
Show(NormalDistributionPictures.Bell(mean, deviation), "The density of a normal distribution, with a line at its mean");
```

The exponent is zero at $x = \mu$ and negative everywhere else, so the density peaks at the mean. It depends on $x$ only through $(x - \mu)^2$, which makes the curve symmetric.

Changing $\textcolor{#b04c06}{\mu}$ shifts the curve along the axis. Changing $\textcolor{#2f45b8}{\sigma}$ stretches it, and because the total area has to stay at 1, a wider curve is also a lower one. Halving $\sigma$ doubles the height of the peak.

## An example with heights

```csharp hidden beside
Show(NormalDistributionPictures.Dots(people: 100), "The heights of 100 people as dots, stacked in groups of 2 cm");
```

Adult heights are a standard example. These are 100 simulated heights from $\mathcal{N}(170, 49)$ in centimetres, stacked in groups of 2 cm. The sample is centred near 170, but at this size its shape is still uneven.

```csharp hidden beside
Show(NormalDistributionPictures.BarsAndCurve(), "A histogram of 10,000 heights, which follows the density of the normal distribution");
```

With 10,000 heights, the histogram follows the density closely. Its bars are scaled to have a total area of 1, so that the two can share an axis.

Real heights are only approximately normal, and the fit is better for men and women separately than for everyone together.

## Probability as area

```csharp hidden beside
Show(NormalDistributionPictures.Area(from: 170, to: 177, "34%"), "The area under the density between 170 and 177 cm, which is 34%");
```

The probability that $X$ lies between two values is the area under the density between them:

$$
P(a \le X \le b) = \int_a^b f(x) \, dx
$$

From 170 to 177 cm it's about 0.34, or 34% of adults.

The density itself isn't a probability. The probability of any single exact value is 0, and for a small enough $\sigma$ the density goes above 1.

This integral has no closed form in elementary functions, so in practice it's computed numerically.

## Standardising

```csharp hidden beside
Show(NormalDistributionPictures.StepsFromTheMean(), "184 cm is two standard deviations above the mean of 170 cm");
```

The *z-score* of a value is its distance from the mean, measured in standard deviations:

$$
z = \frac{x - \textcolor{#b04c06}{\mu}}{\textcolor{#2f45b8}{\sigma}}
$$

A height of 184 cm has $z = (184 - 170) / 7 = 2$.

If $X$ is normal, then $Z = (X - \mu) / \sigma$ follows the *standard normal distribution*, $\mathcal{N}(0, 1)$. Every question about a normal distribution can therefore be answered with this one. Its cumulative distribution function is written $\Phi$, and

$$
P(X > 184) = 1 - \Phi(2) \approx 0.023
$$

## The 68-95-99.7 rule

Standardising also means that the probability of being within a given number of standard deviations of the mean is the same for every normal distribution.

```csharp hidden beside
Show(NormalDistributionPictures.Within(1, "68%"), "68% of the area is within one standard deviation of the mean, from 163 to 177 cm");
```

About 68% of the probability is within one standard deviation of the mean. For the heights, that is 163 to 177 cm.

```csharp hidden beside
Show(NormalDistributionPictures.Within(2, "95%"), "95% of the area is within two standard deviations of the mean, from 156 to 184 cm");
```

Within two, it's about 95%. The exact figure is 95.45%, and an interval of exactly 95% is $\mu \pm 1.96\sigma$, which is where the 1.96 in confidence intervals comes from.

```csharp hidden beside
Show(NormalDistributionPictures.Within(3, "99.7%"), "99.7% of the area is within three standard deviations of the mean, from 149 to 191 cm");
```

Within three, it's about 99.7%, leaving roughly 1 value in 370 outside. The tails of a normal distribution are very thin, so it's a poor model for data where extreme values turn up regularly, such as stock market returns.

## The central limit theorem

Normal distributions are common because sums tend towards them. Let $S_n$ be the sum of $n$ independent random variables, all from the same distribution with mean $\mu$ and finite variance $\sigma^2$. For large $n$, approximately,

$$
S_n \sim \mathcal{N}(n\mu, n\sigma^2)
$$

whatever the original distribution looked like.

```csharp hidden beside
var dice = Slider("Number of dice", from: 1, to: 10, step: 1, start: 2);
Show(NormalDistributionPictures.Dice((int)dice), "The probability of each total of the dice, with the normal distribution of the same mean and variance");
```

A single die is uniform, with mean 3.5 and variance $35/12$. The chart compares the total of $n$ dice with $\mathcal{N}(3.5n, 35n/12)$. Two dice give a triangle, and by five or six the difference is hard to see.

The theorem is about sums, and averages too, since an average is a sum divided by $n$. It doesn't say that a large dataset becomes normal. A histogram of 10,000 rolls of one die is still flat.

## In Covary

[`Normal`](https://covary.org/library/numerics/distributions/normal/) has the density, probabilities, quantiles and random samples:

```csharp
using Covary.Numerics.Distributions;

var height = Normal.FromStandardDeviation(
    mean: 170, standardDeviation: 7);

var below = height.CumulativeProbability(177);
var above = height.ProbabilityAbove(184);
var tallest = height.Quantile(0.95);

Show($"Below 177 cm: {100 * below:F1}%");
Show($"Above 184 cm: {100 * above:F2}%");
Show($"95% are below {tallest:F1} cm");
```

```fsharp
open Covary.Numerics.Distributions

let height =
    Normal.FromStandardDeviation(
        mean = 170.0, standardDeviation = 7.0)

let below = height.CumulativeProbability 177.0
let above = height.ProbabilityAbove 184.0
let tallest = height.Quantile 0.95

Show $"Below 177 cm: {100.0 * below:F1}%%"
Show $"Above 184 cm: {100.0 * above:F2}%%"
Show $"95%% are below {tallest:F1} cm"
```

`CumulativeProbability` is $P(X \le x)$, and `Quantile` is its inverse. `ProbabilityAbove(184)` is the $1 - \Phi(2)$ from earlier.
