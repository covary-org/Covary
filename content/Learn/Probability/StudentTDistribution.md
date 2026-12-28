# Student's t-distribution

Student's t-distribution is bell-shaped and symmetric like the [normal distribution](NormalDistribution.md), but with heavier tails. It has one parameter, the *degrees of freedom* $\nu$, and we write

$$
T \sim t_\nu
$$

It's named after "Student", the pen name of William Sealy Gosset, who published it in 1908 while working for the Guinness brewery.

## The density

$$
f(t) = \frac{\Gamma\left(\frac{\nu + 1}{2}\right)}{\sqrt{\nu \pi} \; \Gamma\left(\frac{\nu}{2}\right)} \left(1 + \frac{t^2}{\nu}\right)^{-\frac{\nu + 1}{2}}
$$

The fraction at the front is a constant that makes the area 1. The shape comes from the bracket, which falls like a power of $t$. A normal density falls like $e^{-t^2/2}$, which is far quicker.

```csharp hidden beside
using Covary.Numerics.Distributions;

var degrees = Slider("Degrees of freedom", from: 1, to: 30, step: 1, start: 3);
Show(DistributionPictures.StudentTAndNormal(degrees), "The t density is lower in the middle and higher in the tails than the standard normal density");
```

With few degrees of freedom, the t-distribution has a lower peak and noticeably more area in its tails. As $\nu$ grows it approaches the standard normal, and by 30 the curves almost coincide.

At $\nu = 1$ it's the *Cauchy distribution*, whose tails are so heavy that it has no mean.

The mean is 0 for $\nu > 1$. For $\nu > 2$ the variance is

$$
\text{Var}(T) = \frac{\nu}{\nu - 2}
$$

which is above 1 and gets closer to it as $\nu$ grows.

## Where it comes from

Take $n$ independent values from a normal distribution with mean $\mu$ and standard deviation $\sigma$. Their mean $\bar{x}$ has standard deviation $\sigma / \sqrt{n}$, so

$$
\frac{\bar{x} - \mu}{\sigma / \sqrt{n}} \sim \mathcal{N}(0, 1)
$$

In practice $\sigma$ is rarely known. If we replace it with the standard deviation $s$ of the sample, the result is no longer normal, because $s$ varies from sample to sample as well. It follows a t-distribution with $n - 1$ degrees of freedom:

$$
\frac{\bar{x} - \mu}{s / \sqrt{n}} \sim t_{n - 1}
$$

This is what t-tests and confidence intervals for a mean are based on. A 95% interval for $\mu$ is $\bar{x} \pm t^* s / \sqrt{n}$, where $t^*$ is the 97.5% quantile. With 6 values, so 5 degrees of freedom, $t^* = 2.57$. The normal distribution would give 1.96, and an interval that's too narrow.

## Data with outliers

The t-distribution is also used as a model for data in its own right, after shifting it to a centre and stretching it by a scale. Its heavy tails leave room for a few extreme values, so they pull a fit around much less than they would with a normal distribution.

## In Covary

[`StudentT`](https://covary.org/library/numerics/distributions/student-t/) takes the degrees of freedom, and optionally a median and a scale:

```csharp
using Covary.Numerics.Distributions;

var t = new StudentT(5);
var normal = Normal.FromStandardDeviation(
    mean: 0, standardDeviation: 1);

Show($"97.5% quantile: {t.Quantile(0.975):F2}");
Show($"P(T > 3): {t.ProbabilityAbove(3):F4}");
Show($"P(Z > 3): {normal.ProbabilityAbove(3):F4}");
```

```fsharp
open Covary.Numerics.Distributions

let t = StudentT 5.0
let normal =
    Normal.FromStandardDeviation(
        mean = 0.0, standardDeviation = 1.0)

Show $"97.5%% quantile: {t.Quantile 0.975:F2}"
Show $"P(T > 3): {t.ProbabilityAbove 3.0:F4}"
Show $"P(Z > 3): {normal.ProbabilityAbove 3.0:F4}"
```

A value above 3 is about 11 times as likely with 5 degrees of freedom as it is for a standard normal variable.
