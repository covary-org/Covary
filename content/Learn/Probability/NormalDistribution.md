# Normal distribution

The normal distribution is the bell curve. Values near the middle are common, and values far from it are rare. It is also called the Gaussian distribution.

Two numbers decide everything about it. Move them and see what each one does:

```csharp hidden
using Covary.Numerics.Distributions;

var mean = Slider("Mean", from: -3, to: 3, step: 0.5, start: 0);
var deviation = Slider("Standard deviation", from: 0.5, to: 3, step: 0.25, start: 1);
Show(NormalDistributionPictures.Bell(mean, deviation), "A bell curve with a line at its mean");
```

- The **mean** $\textcolor{#b04c06}{\mu}$ says where the middle is.
- The **standard deviation** $\textcolor{#2f45b8}{\sigma}$ says how spread out the values are. A small one gives a tall, narrow bell, and a large one a low, wide bell.

We write this as $X \sim \mathcal{N}(\mu, \sigma^2)$, which is read at "X is normally distributed with mean $\mu$ and variance $\sigma^2$". The second number is the **variance**, which is the standard deviation squared. So $\mathcal{N}(170, 49)$ has a standard deviation of 7, and not 49.

## Area is probability

Say that some heights have a mean of 170 cm and a standard deviation of 7 cm. How likely is a height between 170 and 177? It is the area under the curve between them:

```csharp hidden
var heights = Normal.FromStandardDeviation(mean: 170, standardDeviation: 7);
Show(NormalDistributionPictures.Area(heights, from: 170, to: 177), "The area under the curve between 170 and 177 is 34% of the whole area");
```

The whole area under the curve is 1, because it is certain that we get *some* height. How high the curve is at a point is called the *density*. A density is not a probability by itself, and it can even be more than 1.

## 68, 95 and 99.7

For every normal distribution, the same share of the values is close to the mean:

```csharp hidden
Show(NormalDistributionPictures.ThreeWidths(), "68% of the area is within 1 standard deviation of the mean, 95% within 2, and 99.7% within 3");
```

So about 95% of our heights are between $170 - 2 \times 7 = 156$ and $170 + 2 \times 7 = 184$ cm.

## How unusual is a value?

Count how many standard deviations it is from the mean. This is called its *z-score*:

$$
z = \frac{x - \textcolor{#b04c06}{\mu}}{\textcolor{#2f45b8}{\sigma}}
$$

For a height of 184 cm:

$$
z = \frac{184 - \textcolor{#b04c06}{170}}{\textcolor{#2f45b8}{7}} = 2
$$

About 95% of the values are within 2 standard deviations, so about 5% are not. Half of those are on the high side, so about 2.5% of the heights are above 184 cm. The exact answer is 2.28%, because the 95% was rounded.

## Where does the bell come from?

Roll one die, and every number is equally likely. Now roll several and add them up:

```csharp hidden
var dice = Slider("Number of dice", from: 1, to: 10, step: 1, start: 2);
Show(NormalDistributionPictures.Dice((int)dice), "The probability of each total of the dice, beside a normal distribution");
```

One die is flat, and two make a triangle. With more dice, the shape gets closer and closer to a bell. The same happens when you add up almost any independent random things of a similar size. This is the *central limit theorem*, and it is why the normal distribution turns up so often.

It does not mean that all data is normal. Roll one die 10,000 times, and the chart of the rolls stays flat. It is the **totals** that make a bell.

<details>
<summary>What is the formula of the curve?</summary>

$$
f(x) = \frac{1}{\textcolor{#2f45b8}{\sigma} \sqrt{2\pi}} \exp\left( -\frac{(x - \textcolor{#b04c06}{\mu})^2}{2 \textcolor{#2f45b8}{\sigma}^2} \right)
$$

The part inside $\exp$ is $-\frac{1}{2} z^2$, with the z-score from above. It is 0 at the mean, where the curve is highest, and the curve falls quickly on both sides. The fraction in front makes the whole area 1.

</details>

## In Covary

Make a [`Normal`](https://covary.org/library/numerics/distributions/normal/), and then ask it for what you need:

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

`Sample` gives random values from it. Here are 2,000 of them, and they fill the curve:

```csharp hidden
Show(NormalDistributionPictures.Samples(heights, count: 2000), "A histogram of 2,000 random heights, which follows the bell curve");
```
