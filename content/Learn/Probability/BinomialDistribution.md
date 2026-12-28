# Binomial distribution

A binomial distribution describes the number of successes in $n$ independent trials, each with the same probability $p$ of success. Each trial follows a [Bernoulli distribution](BernoulliDistribution.md), and we write the total as

$$
X \sim \text{B}(n, p)
$$

Examples are the number of heads in 10 coin flips, or of faulty parts in a batch of 200.

## Counting sequences

$X$ is a whole number from 0 to $n$, and most of its values can happen in several ways.

```csharp hidden beside
using Covary.Numerics.Distributions;

Show(BinomialDistributionPictures.Sequences(), "The eight results of three trials, in columns of 1, 3, 3 and 1 for 0, 1, 2 and 3 successes");
```

Three trials have eight possible results, shown here with S for a success and F for a failure. Three of them have exactly two successes.

The trials are independent, so their probabilities multiply. Any sequence with two successes has probability $p^2(1 - p)$ whatever the order. With $p = 0.6$,

$$
P(X = 2) = 3 \times 0.6^2 \times 0.4 = 0.432
$$

## The formula

In general, a sequence with $k$ successes has $n - k$ failures, so its probability is $p^k (1 - p)^{n - k}$. The number of such sequences is the *binomial coefficient*, read as "$n$ choose $k$":

$$
\binom{n}{k} = \frac{n!}{k! \, (n - k)!}
$$

Multiplying the two gives

$$
P(X = k) = \binom{n}{k} p^k (1 - p)^{n - k}
$$

```csharp hidden beside
var p = Slider("p", from: 0.05, to: 0.95, step: 0.05, start: 0.6);
var trials = Slider("Trials", from: 1, to: 40, step: 1, start: 10);
Show(BinomialDistributionPictures.Probabilities((int)trials, p), "The probability of each number of successes, with a line at the mean");
```

The probabilities rise to a peak near $np$ and then fall. At $p = 0.5$ they're symmetric. Moving $p$ towards 0 or 1 skews them, although the skew fades as $n$ grows.

With more trials, each single value becomes less likely, because the probability is shared among more of them. Exactly 5 heads in 10 fair flips has probability 0.246, but exactly 50 in 100 only 0.080.

## Mean and variance

Write $X$ as a sum of Bernoulli trials, $X = X_1 + \dots + X_n$. Each has mean $p$ and variance $p(1 - p)$. Means always add, and variances add when the variables are independent, so

$$
\mathbb{E}[X] = np, \qquad \text{Var}(X) = np(1 - p)
$$

For $n = 10$ and $p = 0.6$, the mean is 6 and the variance is 2.4.

## The normal approximation

A sum of independent trials is what the [central limit theorem](NormalDistribution.md#the-central-limit-theorem) is about, so for large $n$ the binomial is close to a normal distribution with the same mean and variance.

```csharp hidden beside
var count = Slider("Trials", from: 5, to: 150, step: 5, start: 10);
Show(BinomialDistributionPictures.NormalCurve((int)count, 0.1), "The probabilities for p = 0.1, with the normal distribution of the same mean and variance");
```

This is $p = 0.1$, where the fit starts out badly. With 10 trials the bars are pressed against 0, while the normal curve carries on below it. By 100 trials the two are close.

A common rule of thumb is to use the approximation only when $np$ and $n(1 - p)$ are both at least 10.

## When it doesn't apply

The formula relies on independent trials with a fixed $p$. Drawing cards without putting them back breaks this, because each draw changes what's left in the pack. Take two cards from a pack of two red and two black. The chance of one of each colour is $2/3$, because whichever card comes first, two of the three left are the other colour. $\text{B}(2, 0.5)$ gives $1/2$.

If the population is much larger than the sample, the difference is small enough to ignore.

## In Covary

[`Binomial`](https://covary.org/library/numerics/distributions/binomial/) takes the number of trials and the probability of a success. This is the number of sixes in four rolls of a die:

```csharp
using Covary.Numerics.Distributions;

var sixes = new Binomial(
    trials: 4, successProbability: 1.0 / 6);

var one = sixes.Probability(1);
var some = sixes.ProbabilityAbove(0);

Show($"Exactly one six: {one:F3}");
Show($"At least one six: {some:F3}");
Show($"Mean: {sixes.Mean:F3}");
```

```fsharp
open Covary.Numerics.Distributions

let sixes =
    Binomial(
        trials = 4, successProbability = 1.0 / 6.0)

let one = sixes.Probability 1
let some = sixes.ProbabilityAbove 0

Show $"Exactly one six: {one:F3}"
Show $"At least one six: {some:F3}"
Show $"Mean: {sixes.Mean:F3}"
```

At least one six is slightly more likely than not. You can check it by hand from the chance of no sixes at all, $1 - (5/6)^4 \approx 0.518$.
