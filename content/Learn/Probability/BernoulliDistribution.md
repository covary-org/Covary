# Bernoulli distribution

A Bernoulli distribution describes a single trial with two possible outcomes. One of them is called a success and counts as 1, and the other is a failure and counts as 0. Its only parameter is $p$, the probability of a success, and we write

$$
X \sim \text{Bernoulli}(p)
$$

A coin flip is the usual example, with heads as the success. Anything with a yes or no answer fits too, such as whether a part is faulty or whether an email is spam. "Success" is only a name, and often labels the outcome nobody wants.

## The two probabilities

```csharp hidden beside
using Covary.Numerics.Distributions;
using Covary.Numerics.Sampling;

var p = Slider("p", from: 0, to: 1, step: 0.05, start: 0.3);
Show(BernoulliDistributionPictures.Probabilities(p), "Two bars, for the probability of 0 and the probability of 1");
```

The probabilities of the two outcomes add up to 1:

$$
\begin{aligned}
P(X = 1) &= p \\
P(X = 0) &= 1 - p
\end{aligned}
$$

They can also be written as one formula, for $x = 0$ or $1$:

$$
P(X = x) = p^x (1 - p)^{1 - x}
$$

This looks like a trick, but it's useful when you multiply the probabilities of many trials together, because the exponents add up to the numbers of successes and failures.

## Mean and variance

The mean weights each outcome by its probability:

$$
\mathbb{E}[X] = 1 \cdot p + 0 \cdot (1 - p) = p
$$

For the variance, note that $0^2 = 0$ and $1^2 = 1$, so $X^2 = X$ and $\mathbb{E}[X^2] = p$ as well. Then

$$
\text{Var}(X) = \mathbb{E}[X^2] - \mathbb{E}[X]^2 = p - p^2 = p(1 - p)
$$

```csharp hidden beside
Show(BernoulliDistributionPictures.Variance(), "The variance p(1 - p), which is 0 at both ends and largest at one half");
```

The variance is largest at $p = 0.5$, where the outcome is hardest to predict, and even there it's only 0.25. At $p = 0$ or $p = 1$ the outcome is certain, so the variance is 0.

## Estimating the probability

If $p$ is unknown, the natural estimate is the share of successes in a sample. Since successes count as 1 and failures as 0, that share is just the sample mean.

```csharp hidden beside
Show(BernoulliDistributionPictures.ShareOfSuccesses(p: 0.3, trials: 500), "The share of successes over 500 trials, which moves a lot at first and settles near 0.3");
```

These are 500 simulated trials with $p = 0.3$. The share jumps around at first and then settles near 0.3.

After $n$ independent trials, the standard deviation of the share is

$$
\sqrt{\frac{p(1 - p)}{n}}
$$

which is about 0.02 here. Because of the square root, halving the error takes four times as many trials.

Early bad luck isn't paid back later. The trials are independent, so a run of failures doesn't make the next success any more likely. The run just matters less and less as $n$ grows.

## In Covary

[`Bernoulli`](https://covary.org/library/numerics/distributions/bernoulli/) takes the probability of a success:

```csharp
using Covary.Numerics.Distributions;
using Covary.Numerics.Sampling;

var trial = new Bernoulli(0.3);
int[] sample = trial.Sample(new PhiloxRandom(1), 500);

Show($"Mean: {trial.Mean:F2}");
Show($"Variance: {trial.Variance:F2}");
Show($"Share of successes: {sample.Average():F3}");
```

```fsharp
open Covary.Numerics.Distributions
open Covary.Numerics.Sampling

let trial = Bernoulli 0.3
let sample = trial.Sample(PhiloxRandom 1, 500)

Show $"Mean: {trial.Mean:F2}"
Show $"Variance: {trial.Variance:F2}"
Show $"Share of successes: {Seq.averageBy float sample:F3}"
```

The number of successes in several independent trials follows a [binomial distribution](BinomialDistribution.md).
