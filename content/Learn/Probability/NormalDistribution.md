# Normal distribution

Normal distributions 

## Building the curve

```csharp hidden beside
using Covary.Numerics.Distributions;

Show(NormalDistributionPictures.Dots(people: 10), "The heights of 10 people as dots, with no clear shape");
```

Say we stop ten people in the street and measure them. Each dot here is a person, sitting above their height, and anyone within the same couple of centimetres goes on top. Ten people don't tell us much.

```csharp hidden beside
Show(NormalDistributionPictures.Dots(people: 100), "The heights of 100 people as dots, which pile up in the middle");
```

After a hundred, they've started to pile up around 170 cm. It's still pretty lumpy though, and if we'd stopped a different hundred people the lumps would be in different places.

```csharp hidden beside
Show(NormalDistributionPictures.Bars(people: 1000), "The heights of 1,000 people as bars, which look like a hill");
```

With a thousand people the dots won't fit any more, so each bar counts how many there are in 2 cm. Most of the lumps have gone and you can see a hill.

```csharp hidden beside
Show(NormalDistributionPictures.BarsAndCurve(), "The heights of 10,000 people as bars, which follow a smooth bell curve");
```

Keep going to ten thousand and the tops of the bars follow a smooth curve almost perfectly. That's the normal distribution. You'll also hear it called a bell curve, or a Gaussian after the mathematician Carl Friedrich Gauss.

The side of the chart now says "density" instead of "people". All that's happened is that the bars have been scaled so their areas add up to 1, which will come in handy in a minute.

(The people here are made up, but real heights look much the same if you plot men and women separately.)

## Mean and standard deviation

The whole curve comes from just two numbers, and the sliders change them.

```csharp hidden beside
var mean = Slider("Mean", from: -3, to: 3, step: 0.5, start: 0);
var deviation = Slider("Standard deviation", from: 0.5, to: 3, step: 0.25, start: 1);
Show(NormalDistributionPictures.Bell(mean, deviation), "A bell curve with a line at its mean");
```

The mean $\textcolor{#b04c06}{\mu}$ is the average, so it slides the curve left and right without changing its shape.

The standard deviation $\textcolor{#2f45b8}{\sigma}$ is roughly how far a typical person is from the mean. Turn it down and everyone bunches up in the middle, which makes the curve tall and thin. Turn it up and the whole thing flattens out.

Our heights have a mean of 170 cm and a standard deviation of 7 cm.

## Probability as area

```csharp hidden beside
Show(NormalDistributionPictures.Area(from: 170, to: 177, "34%"), "The area under the curve between 170 and 177 cm is 34% of the whole area");
```

What are the chances that the next person we stop is between 170 and 177 cm? The curve gives us that as an area. The shaded part is 34% of everything under the curve, so it'll be roughly one person in three.

You can do this for any two heights you like. Put them far enough apart and you end up shading the lot, which is 100%.

## Counting in standard deviations

Is 7 cm taller than average a lot? For people it's nothing special, but if one pencil in a box was 7 cm longer than the rest you'd notice. It depends on how much the things you're measuring normally vary, and the standard deviation tells us that, so it makes a handy ruler. Each orange arrow below is one standard deviation, or 7 cm.

```csharp hidden beside
Show(NormalDistributionPictures.Within(1, "68%"), "68% of the area is within 1 standard deviation of the mean, from 163 to 177 cm");
```

Go one arrow out in both directions and you've covered 163 to 177 cm. A bit over two thirds of people fit in there.

```csharp hidden beside
Show(NormalDistributionPictures.Within(2, "95%"), "95% of the area is within 2 standard deviations of the mean, from 156 to 184 cm");
```

Two arrows get you from 156 to 184 cm, which is about 95% of people. In a room of 20 you'd expect one person to be outside it.

```csharp hidden beside
Show(NormalDistributionPictures.Within(3, "99.7%"), "99.7% of the area is within 3 standard deviations of the mean, from 149 to 191 cm");
```

By three arrows you've got nearly everyone. The range is 149 to 191 cm, and it misses about 3 people in every 1,000.

None of this depends on heights. Any normal distribution gives you the same 68%, 95% and 99.7%, whatever its mean and standard deviation, so they're worth learning by heart.

## z-scores

```csharp hidden beside
Show(NormalDistributionPictures.StepsFromTheMean(), "From the mean of 170 cm to 184 cm is two steps of one standard deviation");
```

Somebody who's 184 cm tall is 14 cm above the mean, and that's two standard deviations. The number of standard deviations is called a *z-score*:

$$
z = \frac{x - \textcolor{#b04c06}{\mu}}{\textcolor{#2f45b8}{\sigma}} = \frac{184 - \textcolor{#b04c06}{170}}{\textcolor{#2f45b8}{7}} = 2
$$

We know that about 95% of people are within two, so 5% aren't, and half of those will be at the short end. That leaves 2.5% who are taller than 184 cm, or one person in 40.

## Why a bell?

Heights are complicated, so it's easier to see where the shape comes from with dice. The chart shows how likely each total is, and the slider adds more dice.

```csharp hidden beside
var dice = Slider("Number of dice", from: 1, to: 10, step: 1, start: 2);
Show(NormalDistributionPictures.Dice((int)dice), "The probability of each total of the dice, beside a normal distribution");
```

A single die is completely flat, because a 1 is as likely as a 6. Add a second and you get a triangle, since there are six different ways to roll a 7 but only one way to roll a 12.

By five or six dice it's hard to tell the bars from the curve. To get the highest total you'd need a six on every single die, while there are loads of ways to end up somewhere in the middle, so that's where most of the probability goes.

This works for almost anything you can add up, as long as the parts are independent and no single one swamps the rest. It's called the *central limit theorem*. Height is a bit like this as well, because thousands of genes each make a tiny difference to it.

One thing that catches people out is thinking that more data will make anything normal. If you roll one die 10,000 times and chart the rolls, you get six bars of about the same height. The bell only turns up when you add things together.

<details>
<summary>The formula</summary>

$$
f(x) = \frac{1}{\textcolor{#2f45b8}{\sigma} \sqrt{2\pi}} \exp\left( -\frac{(x - \textcolor{#b04c06}{\mu})^2}{2 \textcolor{#2f45b8}{\sigma}^2} \right)
$$

It looks worse than it is. The part inside $\exp$ is just $-\frac{1}{2} z^2$, so the curve is highest at the mean, where $z = 0$, and drops off quickly on both sides. The fraction at the front makes the total area 1.

You'll often see a normal distribution written as $\mathcal{N}(\mu, \sigma^2)$. The second number there is the *variance*, which is the standard deviation squared, so our heights are $\mathcal{N}(170, 49)$. It's an easy one to trip over.

</details>

## In Covary

Create a [`Normal`](https://covary.org/library/numerics/distributions/normal/) and ask it for whatever you need:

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

That 2.28% is a touch lower than the 2.5% we worked out by hand, because the 95% is really 95.45%. If you want some made-up people of your own, call `Sample`, which is where the ones at the top of this page came from.
