# Beta distribution

A beta distribution describes a quantity between 0 and 1, which makes it the natural choice for an unknown probability or proportion. It has two positive parameters, $\alpha$ and $\beta$:

$$
X \sim \text{Beta}(\alpha, \beta)
$$

## The density

$$
f(x) = \frac{x^{\alpha - 1} (1 - x)^{\beta - 1}}{\text{B}(\alpha, \beta)}, \qquad 0 < x < 1
$$

The *beta function* $\text{B}(\alpha, \beta)$ is the constant that makes the area 1.

```csharp hidden beside
using Covary.Numerics.Distributions;

var a = Slider("α", from: 1, to: 15, step: 1, start: 4);
var b = Slider("β", from: 1, to: 15, step: 1, start: 2);
Show(DistributionPictures.Density(new Beta(a, b), 0, 1, top: 5), "The density of a beta distribution between 0 and 1, with a line at its mean");
```

Raising $\alpha$ pushes the curve towards 1, and raising $\beta$ pushes it towards 0. Raising both makes it narrower. At $\alpha = \beta = 1$ it's flat, which is the [uniform distribution](UniformDistribution.md) on 0 to 1.

The mean depends only on the balance between them:

$$
\mathbb{E}[X] = \frac{\alpha}{\alpha + \beta}
$$

The variance is

$$
\frac{\alpha \beta}{(\alpha + \beta)^2 (\alpha + \beta + 1)}
$$

Below 1, which the sliders leave out, a parameter makes the density rise to infinity at its end of the interval.

## Learning a probability

The beta distribution is used most in Bayesian statistics. Suppose $p$ is the unknown probability of a success, and our belief about it before seeing any data, the *prior*, is $\text{Beta}(\alpha, \beta)$. After $k$ successes in $n$ trials, the updated belief, the *posterior*, is

$$
p \mid \text{data} \sim \text{Beta}(\alpha + k, \, \beta + n - k)
$$

Updating is only a matter of adding the successes to $\alpha$ and the failures to $\beta$.

```csharp hidden beside
var trials = Slider("Trials", from: 0, to: 100, step: 10, start: 10);
Show(DistributionPictures.PriorAndPosterior((int)trials), "A wide prior centred on one half, and a posterior that gets narrower around 0.7 as the number of trials grows");
```

The prior here is $\text{Beta}(2, 2)$, a weak belief that $p$ is somewhere around a half. In the data, 70% of the trials succeed.

After 10 trials the posterior is $\text{Beta}(9, 5)$, with mean $9 / 14 \approx 0.64$, so the prior still pulls it below 0.7. By 100 trials the data dominates, and the curve is much narrower.

<details>
<summary>Why is the posterior another beta distribution?</summary>

By Bayes' theorem, the posterior is proportional to the likelihood times the prior. The [binomial](BinomialDistribution.md) likelihood of $k$ successes is proportional to $p^k (1 - p)^{n - k}$, so

$$
p^k (1 - p)^{n - k} \times p^{\alpha - 1} (1 - p)^{\beta - 1} = p^{\alpha + k - 1} (1 - p)^{\beta + n - k - 1}
$$

This is the density of $\text{Beta}(\alpha + k, \beta + n - k)$ without its constant. A prior that keeps its form like this is called *conjugate* to the likelihood.

</details>

## In Covary

[`Beta`](https://covary.org/library/numerics/distributions/beta/) gives the posterior and an interval that contains $p$ with probability 95%:

```csharp
using Covary.Numerics.Distributions;

var (successes, failures) = (7, 3);
var posterior = new Beta(2 + successes, 2 + failures);

var low = posterior.Quantile(0.025);
var high = posterior.Quantile(0.975);

Show($"Mean: {posterior.Mean:F3}");
Show($"95% interval: {low:F3} to {high:F3}");
Show($"Above one half: {posterior.ProbabilityAbove(0.5):F3}");
```

```fsharp
open Covary.Numerics.Distributions

let successes, failures = 7.0, 3.0
let posterior = Beta(2.0 + successes, 2.0 + failures)

let low = posterior.Quantile 0.025
let high = posterior.Quantile 0.975

Show $"Mean: {posterior.Mean:F3}"
Show $"95%% interval: {low:F3} to {high:F3}"
Show $"Above one half: {posterior.ProbabilityAbove 0.5:F3}"
```
