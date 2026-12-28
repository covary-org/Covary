# Exponential distribution

An exponential distribution describes the wait until the next event, when events happen independently and at a constant average rate. Its parameter is the rate $\lambda$, the average number of events per unit of time:

$$
X \sim \text{Exponential}(\lambda)
$$

## The density

$$
f(x) = \lambda e^{-\lambda x}, \qquad x \ge 0
$$

```csharp hidden beside
using Covary.Numerics.Distributions;

var rate = Slider("Rate λ", from: 0.25, to: 2, step: 0.25, start: 0.5);
Show(DistributionPictures.Density(new Exponential(rate), 0, 8, top: 2), "A density that is highest at 0 and falls away, with a line at its mean");
```

The density is highest at 0, so short waits are the most common, but there's a long tail of longer ones. The mean and the standard deviation are the same:

$$
\mathbb{E}[X] = \frac{1}{\lambda}, \qquad \text{Var}(X) = \frac{1}{\lambda^2}
$$

At a rate of 0.5 events per minute, the average wait is 2 minutes.

Integrating the density gives the probability of waiting longer than $x$:

$$
P(X > x) = e^{-\lambda x}
$$

Some software takes the mean $1 / \lambda$ as its parameter, so check which one it expects.

## Waits and counts

The [Poisson distribution](PoissonDistribution.md) counts the events in a fixed time, and the exponential distribution measures the gaps between them. They describe the same process.

```csharp hidden beside
Show(DistributionPictures.EventsSoFar(rate: 0.5, minutes: 60), "A staircase that goes up by one at each event, near a straight line for the average");
```

This is an hour of simulated events at $\lambda = 0.5$ per minute. The staircase goes up by one at each event. The width of each step is an exponential wait, and the height reached after $t$ minutes is a Poisson count with mean $\lambda t$.

The formula for $P(X > x)$ follows from this. Waiting longer than $x$ means that no events happen in a time $x$, and a Poisson distribution with mean $\lambda x$ gives that probability $e^{-\lambda x}$.

## It has no memory

If you've already waited for a time $s$, the remaining wait has the same distribution as a new one:

$$
P(X > s + t \mid X > s) = \frac{e^{-\lambda (s + t)}}{e^{-\lambda s}} = e^{-\lambda t} = P(X > t)
$$

This suits radioactive decay, where an old atom is no more likely to decay than a new one. It doesn't suit anything that wears out. A ten-year-old car is more likely to break down this year than a new one, and the Weibull distribution is a common choice there.

## In Covary

[`Exponential`](https://covary.org/library/numerics/distributions/exponential/) takes the rate:

```csharp
using Covary.Numerics.Distributions;

var wait = new Exponential(rate: 0.5);

Show($"Mean: {wait.Mean:F1} minutes");
Show($"Median: {wait.Quantile(0.5):F2} minutes");
Show($"More than 5 minutes: {wait.ProbabilityAbove(5):F3}");
```

```fsharp
open Covary.Numerics.Distributions

let wait = Exponential(rate = 0.5)

Show $"Mean: {wait.Mean:F1} minutes"
Show $"Median: {wait.Quantile 0.5:F2} minutes"
Show $"More than 5 minutes: {wait.ProbabilityAbove 5.0:F3}"
```

The median is $\ln 2 / \lambda$, which is shorter than the mean because of the long tail.
