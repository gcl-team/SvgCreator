# Clock

**Goal:** an analogue clock on a dark ground: Roman numerals and minute dots, an inner face in two layers (a ladder-rimmed quarter, and the rest with rays and a worn plate), three silver hands of different sizes, and a light flare. The hands are set to a time when the SVG is made, and a page script can turn them afterwards to keep the clock in time.

```sh
svgcreator clock -o clock.svg                          # 1200 × 800, showing 7:29:04
svgcreator clock -o noon.svg --time 12:00:00 --glow false
svgcreator clock -o gold.svg --hand-color '#d8c084'
```

```csharp
var svg = new ClockGenerator().Create(new ClockOptions { Time = new TimeOnly(10, 8, 30) });
```

Code: `src/SvgCreator/ClockGenerator.cs`, `ClockOptions.cs` (public API), `src/SvgCreator/Svg/ClockWriter.cs` (drawing)

## Layout

Everything is drawn around the clock's centre at (0, 0), inside a group translated to the middle of the canvas. The clock's radius `R` is 0.4 × the canvas's shorter side, and every size is a fraction of `R`.

| Part | Group | Radius (× R) |
|---|---|---|
| Numerals and minute dots | `clock-dial` | 1 |
| Inner face, in two layers (below) | `clock-face` | 0–0.9 |
| Flare (streak and core) | `clock-glow` | across the canvas |

Each numeral is turned by its own `rotate(i × 30)`, so its top faces outward and VI is upside down. The dots are one path of small circles, skipping the twelve numeral positions.

## Two face layers

The two parts are different artwork, not one face cut in two:

| Id | Covers | What's in it |
|---|---|---|
| `clock-quarter` | IX to XII, clipped to that 90° wedge | A ladder rim (0.62–0.855): a metal band with two rows of dark windows, a cell every 12°. A thin outer rail (0.875–0.893). A dark recess with two faint rings and three tapered struts. |
| `clock-rest` | XII round to IX, clipped to that 270° wedge | A **fan of rays** of uneven length from XII toward II. A **worn plate** (0.3–0.74, 100°–235°) with a groove and two seams. **Rim ticks** on a thin rail from II round to VIII, longer every 30°. The ladder rim carried on from VIII up to IX. |

Hide one layer to show the other alone, for example `#clock-rest { display: none }`, or animate it into view. The numerals, hands and flare sit outside both layers, so they always show.

Together the two wedges make the whole face, and either alone is a clean cut. Where the rest's ladder meets the quarter's at IX, the cells line up.

**Lesson: nothing long and straight may point out from the centre.** The rest used to have a tower standing from the centre to XII, as in the reference. On a clock it read as a fourth hand, so it was removed. Without it nothing crosses XII, and the rest went back to a strict wedge.

### Following the reference

The face went through four versions:

1. **Hairlines** (gear, spokes and rings, all one colour and one opacity) read as a diagram.
2. **More detail** (riveted panels, a minute scale and a receding tunnel of rings) looked busier but no closer to the reference.
3. **Metal plates**, the same all the way round. Better, but the shapes were still off.
4. **Two different parts**, laid out from the reference: the ladder rim and recess in the quarter, and the rays, worn plate and ticks in the rest. About 16 KB by default.

**Lesson: tracing the reference doesn't work for this.** The quarter in the reference is about 250 × 280 pixels, blurred, partly blown out by the flare, and grey on near-black. The line tracer (built for dark lines on a light ground) found almost nothing at default settings. Tuned for faint contrast, it gave thick, wobbly outlines with the hand and numerals fused into the face. Tracing was useful as a **measurement** instead: where the rim sits, how deep it is, how many cells per quarter. The face is then drawn from those proportions, so it stays sharp at any size and the hands stay separate.

**Lesson: surfaces, not lines, make metal.** Large filled areas, lit and shaded, read as solid. Many thin lines read as drawing, however many there are. What makes the face look like metal:

- **Light from the centre.** Each layer is masked by a radial falloff, at full strength near the flare and 0.3 at the rim, so the face fades into the dark away from the light. A mask dims fills and strokes alike, which an overlay can't do.
- **Bevelled edges.** Each band has a thin white edge outside and a thin black edge inside, so it looks raised.
- **Wear.** The worn plate goes through a filter: fractal noise (`feTurbulence`, about 45 cycles per radius) becomes the plate's alpha, so the metal looks patchy. At 18 cycles per radius with a harder threshold, the patches were big blotches that read as rust or camouflage.
- **Dark recesses.** The windows, grooves and seams are black at partial opacity, so they read as cut into the metal whatever the face colour.

## The hands

| Hand | Length | Blade width | Shaft | Tail |
|---|---|---|---|---|
| `hour-hand` | 0.50 | 0.085 | 0.035 | 0.14 |
| `minute-hand` | 0.76 | 0.065 | 0.022 | 0.16 |
| `second-hand` | 0.88 | 0.032 | 0.008 | 0.24 |

All three hands use one blade outline, scaled differently. The outline is a spear: concave flanks curve out from the tip to swept-back barbs, then step in to a neck. A shaft tapers from there through the centre to a diamond counterweight. Each blade is drawn three times on top of itself:

1. Filled with `HandColor`.
2. A bevel gradient over it: dark on the left flank, a bright ridge, light on the right. The gradient uses `objectBoundingBox`, so it turns with the hand. Because it's only black and white at partial opacity, any `HandColor` works.
3. A thin bright line down the middle.

The hub cap sits outside the hand groups because it doesn't turn.

### Turning the hands from a page

Each hand is a group with an id and a single `transform="rotate(degrees)"`, measured clockwise from XII. The group's parent already sits at the centre, so replacing that transform is all a script needs to do:

```js
function tick() {
  const d = new Date();
  const s = d.getSeconds() + d.getMilliseconds() / 1000;
  const m = d.getMinutes() + s / 60;
  const h = (d.getHours() % 12) + m / 60;
  svg.getElementById('hour-hand').setAttribute('transform', `rotate(${h * 30})`);
  svg.getElementById('minute-hand').setAttribute('transform', `rotate(${m * 6})`);
  svg.getElementById('second-hand').setAttribute('transform', `rotate(${s * 6})`);
  requestAnimationFrame(tick);
}
```

The SVG has to be inline in the page, or loaded with `<object>` or `<iframe>`. An `<img>` can't be scripted. No script is embedded in the file.

The angles at generation time follow the same arithmetic (`ClockWriter.Angles`): each hand includes the smaller units, so at 7:29:04 the hour hand is at 224.53°, almost halfway from VII to VIII, rather than pointing straight at VII.

**Ids are not prefixed.** The other generators prefix every id with `svgcreator-`, but these ids are meant to be typed by hand in page scripts, so they're short. Two clocks on one page will need their ids renamed. The definitions (`svgcreator-clock-bevel`, `-hand-shadow`, `-haze`, `-streak`, `-core`, `-falloff`, and `svgcreator-clock-{W}x{H}-quarter`/`-rest`/`-light`/`-grunge`) follow the usual rule: an id names everything its definition depends on.

## The flare

There are three radial gradients:

- A faint blue haze behind the face.
- A thin horizontal streak as wide as the canvas.
- A bright core at the centre.

The streak and the core are drawn over the hands with `mix-blend-mode: screen`, so they only ever lighten, like light coming through the face. The flare is two groups (`clock-haze` and `clock-glow`); `--glow false` leaves both out.

The hands have an `feDropShadow` so they lift off the grey face.
