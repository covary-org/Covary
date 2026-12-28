# Poisson distribution

A Poisson distribution describes how many events happen in a fixed stretch of time or space, when they happen independently of each other and at a constant average rate. Its only parameter is $\lambda$, the average number of events, and we write

$$
X \sim \text{Poisson}(\lambda)
$$

Typical examples are the calls arriving at a switchboard in an hour, or the radioactive decays a detector counts in a second.

## The probabilities

$$
P(X = k) = \frac{\lambda^k e^{-\lambda}}{k!}, \qquad k = 0, 1, 2, \dots
$$

```csharp hidden beside
using Covary.Numerics.Distributions;

var lambda = Slider("λ", from: 0.5, to: 15, step: 0.5, start: 4);
Show(DistributionPictures.Bars(new Poisson(lambda).Probability, 0, 30, lambda, "Events"), "The probability of each number of events, with a line at the mean");
```

For a small $\lambda$ the distribution is squashed against 0 and skewed to the right. As $\lambda$ grows it becomes more symmetric, and gets close to a [normal distribution](NormalDistribution.md).

The mean and the variance are both equal to $\lambda$:

$$
\mathbb{E}[X] = \text{Var}(X) = \lambda
$$

That gives a quick check on real counts. If their variance is much larger than their mean, a Poisson distribution is the wrong model, usually because the events come in clusters or the rate isn't constant.

## Where it comes from

Split an hour into $n$ short slots, each with probability $\lambda / n$ of containing an event. The number of events is then [binomial](BinomialDistribution.md), with mean $n \times \lambda / n = \lambda$.

```csharp hidden beside
var slots = Slider("Slots", from: 5, to: 100, step: 5, start: 10);
Show(DistributionPictures.BinomialAndPoisson((int)slots), "The binomial probabilities as bars, which move towards the dots of the Poisson distribution as the number of slots grows");
```

As the slots get shorter and $n$ grows, the binomial distribution approaches the Poisson. This is $\lambda = 4$, and by 100 slots there's little left to see between them.

It also works the other way round. The Poisson distribution is a good approximation to a binomial with many trials and a small $p$.

<details>
<summary>Why does the limit have this formula?</summary>

Put $p = \lambda / n$ into the binomial formula and group the terms:

$$
\binom{n}{k} \left(\frac{\lambda}{n}\right)^k \left(1 - \frac{\lambda}{n}\right)^{n - k} = \frac{\lambda^k}{k!} \cdot \frac{n!}{(n - k)! \, n^k} \cdot \left(1 - \frac{\lambda}{n}\right)^n \cdot \left(1 - \frac{\lambda}{n}\right)^{-k}
$$

Now let $n$ grow with $k$ fixed. The second factor is a product of $k$ terms that each tend to 1. The third tends to $e^{-\lambda}$, and the last to 1. What's left is $\lambda^k e^{-\lambda} / k!$.

</details>

## A famous dataset

```csharp hidden beside
Show(DistributionPictures.HorseKicks(), "Observed deaths by horse kick, which match the Poisson distribution closely");
```

In 1898, Ladislaus Bortkiewicz published the number of Prussian soldiers killed by horse kicks in each of 14 army corps over 20 years. The chart has the 10 corps that are usually used, which makes 200 corps-years with 122 deaths.

The mean is $122 / 200 = 0.61$, and the variance is also 0.61. The dots show what a Poisson distribution with that mean predicts.

## In Covary

[`Poisson`](https://covary.org/library/numerics/distributions/poisson/) takes the mean, which can also be fitted from counts with `Poisson.Fit`:

```csharp
using Covary.Numerics.Distributions;

var kicks = new Poisson(0.61);

Show($"No deaths: {kicks.Probability(0):F3}");
Show($"Exactly one: {kicks.Probability(1):F3}");
Show($"Two or more: {kicks.ProbabilityAbove(1):F3}");
```

```fsharp
open Covary.Numerics.Distributions

let kicks = Poisson 0.61

Show $"No deaths: {kicks.Probability 0:F3}"
Show $"Exactly one: {kicks.Probability 1:F3}"
Show $"Two or more: {kicks.ProbabilityAbove 1:F3}"
```

The time between the events follows an [exponential distribution](ExponentialDistribution.md).
