# Centreline strokes

**Goal:** draw each line once, along its middle, as an unfilled stroke, instead of as a thin filled shape whose two edges are both traced. That gives about half the curves, and every stroke is its own path that can be animated drawing itself on.

Code: `Tracing/Skeleton.cs`, `Fitting/StrokeBuilder.cs`, `SvgWriter.WriteStrokes`. Enabled with `--centerline` (`SvgConversionOptions.Centerline`) for the ink of Lines, Threshold and Regions modes.

```mermaid
flowchart LR
    A[Ink mask] --> B[Distance transform<br/>chamfer 3-4]
    A --> C[Zhang–Suen thinning]
    C --> D[Prune spurs]
    D --> E[Split at ends<br/>and junctions]
    E --> J[Chain straight on<br/>through junctions]
    J --> F[Smooth 1-2-1<br/>Schneider fit]
    B --> G[Width = 2·mean − 1]
    F --> H["&lt;path fill=none stroke-width=…&gt;"]
    G --> H
```

On a test mascot (Lines mode): 124 → 58 curves; with chaining, 13 strokes in 2.6 KB (outlines: 3.4 KB); with `--compact`, 5 paths in 2.0 KB.

## Skeleton

**Zhang–Suen thinning** peels boundary pixels off the ink in two alternating sub-passes until only a 1-pixel-wide, 8-connected centreline remains. It was chosen because it's simple, deterministic and keeps topology (a ring stays a ring).

**Width** comes from a **chamfer (3-4) distance transform** of the original ink: each ink pixel's distance to the nearest background, with ink touching background = 1. A line `w` px wide peaks near `(w + 1) / 2` on its centre, so each stroke's width is `2 × mean − 1` over its skeleton pixels.

## Splitting into strokes

### Pitfall: staircases look like junctions

In an 8-connected skeleton, a diagonal staircase pixel often has three neighbours (one orthogonal, two diagonal), which counts as a junction and shatters every slanted line. Neighbours therefore use **m-adjacency**: a diagonal neighbour counts only when neither pixel between them is set. A staircase then has exactly two neighbours per pixel, like any plain run.

**Nodes** are pixels with a neighbour count other than 2: line ends (1) and junctions (3+). Strokes are walked from every node until the next node, and what's left (all degree 2) is closed loops.

### Pitfall: spurs

Thinning leaves short side branches at corners and in thick blobs. A branch from a line end to a junction that is no longer than the line is wide at that junction (plus a pixel) is a **spur** and is removed before the strokes are walked. Real short strokes, such as a whisker leaving a line, survive when they're longer than the line is thick.

## Chaining through junctions

### Pitfall: overhead, not curves, dominates

The skeleton breaks a line wherever another touches it. On a line-heavy illustration, splitting alone gave 348 strokes, 244 of them a single curve segment, and **60% of the file was per-element overhead** (`<path>`, id, width), not path data.

`StrokeChainer` rejoins them before fitting:

- **Junction clusters:** a junction is often several adjacent skeleton pixels. Junction pixels that touch form one cluster, and pieces lying wholly inside a cluster (≤ 3 px, both ends in it) are dropped, since round caps cover them.
- **Pairing:** at each cluster, every pair of arms is scored by the dot product of their directions leaving the junction (measured 5 px along, to ride out the staircase). A pair qualifies when it bends at most **45°** from straight on and its widths differ by at most **1.6×**. Pairs are taken straightest first, each arm used once. So a cross becomes two crossing strokes, and a T becomes the bar plus the stem.
- **Assembly:** linked pieces are followed from a free end into one chain, and chains with no free end close into loops.

The geometry is unchanged. There are fewer, longer strokes, so draw-on animation runs along whole lines, and joins are smoother because the curve continues instead of two caps overlapping.

## Compact output

`--compact` groups strokes by width rounded to **0.5 px** (46 distinct widths at 0.1 px collapse to a handful) and writes each group as **one path** of subpaths. Each subpath starts with an absolute `M`, so their data simply concatenates. This removes most per-element overhead, but strokes lose their ids, so use it for static output, not per-stroke animation.

## Fitting

Pixel centres, smoothed with one `[1 2 1]` pass (open ends stay put) to round off the staircase, are fitted with the same Schneider fitter as outlines ([Curve Fitting](Curve-Fitting.md)): open strokes with end tangents, closed strokes as two halves sharing tangents. A lone pixel becomes a zero-length stroke, which a round cap draws as a dot.

## Output

```xml
<g id="ink" fill="#2b2235" stroke="#2b2235" stroke-linecap="round" stroke-linejoin="round">
  <path id="ink-001" fill="none" stroke-width="3.9" d="M…c…"/>
  <path id="ink-002" fill="none" stroke-width="3.6" d="M…c…Z"/>
</g>
```

**Round caps and joins** rebuild what the skeleton loses: it stops about half a line-width short of each end, and strokes are broken at junctions. Draw-on animation works per path through `getTotalLength()` with `stroke-dasharray` / `stroke-dashoffset`.

## Limits

- **One width per stroke:** tapering lines, such as brush strokes thinning to a tip, become uniform.
- **Filled blobs become lines:** a solid shape (a pupil drawn as a black disc in Threshold mode) is thinned to a short stroke as wide as the blob's average, which loses its outline. Lines mode already outlines such blobs, so it's unaffected.
- **Sharp tips round off:** round joins blunt very acute corners slightly.
- **Chaining is local:** pairing looks only at directions near each junction, so a stroke can continue into the wrong arm where two similar arms leave at similar angles.
- Postmark style looks for a circular frame among outlines, and there are none here.
