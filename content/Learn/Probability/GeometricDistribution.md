# Geometric distribution

A geometric distribution describes how many independent trials it takes to get the first success, when each one succeeds with probability $p$. We write

$$
X \sim \text{Geometric}(p)
$$

Rolling a die until it shows a six is an example, with $p = 1/6$.

## The probabilities

For the first success to come on trial $k$, the first $k - 1$ trials have to fail and the next one has to succeed. The trials are independent, so

$$
P(X = k) = (1 - p)^{k - 1} p, \qquad k = 1, 2, 3, \dots
$$

```csharp hidden beside
using Covary.Numerics.Distributions;

var p = Slider("p", from: 0.1, to: 0.9, step: 0.05, start: 0.2);
Show(DistributionPictures.Bars(Geometric.CountingTrials(p).Probability, 1, 20, 1 / p, "Trials"), "The probability of each number of trials, which falls from the first one on");
```

Each probability is the one before it times $1 - p$. The most likely value is therefore always 1, however small $p$ is, even though the mean can be far to the right of it.

The chart stops at 20, but the distribution doesn't. Any number of trials is possible.

Some books and libraries count only the failures before the first success. Their version starts at 0, and its mean is lower by 1.

## Mean and variance

$$
\mathbb{E}[X] = \frac{1}{p}, \qquad \text{Var}(X) = \frac{1 - p}{p^2}
$$

A six takes 6 rolls on average. The median is only 4, because a few very long waits pull the mean up.

<details>
<summary>Where does the mean come from?</summary>

The wait is longer than $n$ trials exactly when the first $n$ all fail, so $P(X > n) = (1 - p)^n$. For a variable that counts 1, 2, 3 and so on, adding up these probabilities gives the mean, because a wait of 3 is included for $n = 0$, 1 and 2, which is three times. That leaves a geometric series:

$$
\mathbb{E}[X] = \sum_{n=0}^{\infty} P(X > n) = \sum_{n=0}^{\infty} (1 - p)^n = \frac{1}{1 - (1 - p)} = \frac{1}{p}
$$

</details>

## It has no memory

After $m$ failures, the number of further trials needed has the same distribution as at the start:

$$
P(X > m + n \mid X > m) = \frac{(1 - p)^{m + n}}{(1 - p)^m} = (1 - p)^n = P(X > n)
$$

Ten rolls without a six don't bring the next one any closer. The geometric distribution is the only one on 1, 2, 3 and so on with this property. The [exponential distribution](ExponentialDistribution.md) has it for continuous waits.

## In Covary

[`Geometric`](https://covary.org/library/numerics/distributions/geometric/) has the counting convention in the name of the method that creates it:

```csharp
using Covary.Numerics.Distributions;

var rolls = Geometric.CountingTrials(1.0 / 6);

Show($"Mean: {rolls.Mean:F1}");
Show($"Median: {rolls.Quantile(0.5)}");
Show($"More than 10 rolls: {rolls.ProbabilityAbove(10):F3}");
```

```fsharp
open Covary.Numerics.Distributions

let rolls = Geometric.CountingTrials(1.0 / 6.0)

Show $"Mean: {rolls.Mean:F1}"
Show $"Median: {rolls.Quantile 0.5}"
Show $"More than 10 rolls: {rolls.ProbabilityAbove 10:F3}"
```
