# Colour regions

**Goal:** keep the artwork's colours. Instead of outlining the ink, reduce the image to a few flat colours and trace every colour region as a filled Bézier outline, so the result is a coloured vector drawing whose parts a script can address and animate.

Code: `Imaging/ColorQuantizer.cs`, `LineArtTracer.TraceColors`, `SvgWriter.WriteLayers`. Enabled with `--mode Colors` (`ExtractionMode.Colors`).

```mermaid
flowchart LR
    A[RGB] --> B[CIE Lab]
    B --> C[k-means<br/>k = --colors]
    C --> D[Merge specks<br/>&lt; --min-area]
    D --> E[Per colour:<br/>label → trace → fit]
    E --> F["&lt;g id=color-NN&gt;<br/>one path per region"]
```

## Quantizing: k-means in Lab

Clustering runs in **CIE L\*a\*b\*** (full Lab, lightness included; see [Colour Edges](Colour-Edges.md) for the conversion) because Euclidean distance there follows perceived difference: two greys that look alike stay together, and a pale pink doesn't merge with a pale blue of the same brightness.

- **Seeding:** k-means++ with a fixed seed, so the same image always gives the same palette.
- **Sampling:** clustering uses at most 100 000 evenly spaced pixels; afterwards every pixel is assigned to its nearest centre.
- **Fewer colours than asked:** seeding stops once every sample sits on a centre, so a 2-colour image gives a 2-colour palette.

## Pitfall: anti-aliasing fringe

Every edge in a raster has a row of in-between pixels. They either join a neighbouring colour (fine) or win a cluster of their own, which then scatters thin specks along every outline. Two defences:

1. **Speck merging.** Every 4-connected same-colour region smaller than `--min-area` pixels is reassigned to the colour it shares the most border with, repeated until nothing changes. Raise `--min-area` (e.g. 12-30) on noisy or JPEG-compressed images.
2. **Palette colours come from before the merge.** Each colour is the mean RGB of the pixels k-means put in that cluster. Averaging after the merge would mix in the merged specks: a green speck merged into a white field would tint the white.

Even so, some palette slots go to blend colours along dark outlines (on a 10-colour test mascot, 3 of the 10). That's what `--colors` trades: fewer gives cleaner regions but merges similar shades; more keeps shading and turns gradients into bands.

## Tracing each colour

Each colour becomes a binary mask and goes through the normal [components](Connected-Components.md) → [contours](Contour-Tracing.md) → [curve fitting](Curve-Fitting.md) → [shape recognition](Shape-Recognition.md) pipeline, so highlights and pupils come out as native `<circle>`/`<ellipse>` elements. Holes use the even-odd rule as in ink mode: a face region inside the hair is a hole in the hair path, filled by the face path.

### Pitfall: seams between neighbours

Neighbouring regions share exact pixel edges, but each side is curve-fitted separately and may move by up to `--tolerance`, which leaves hairline gaps where the background shows through. Every region therefore gets a **stroke of its own colour, 1 px wide** (half a pixel outward), which closes the seams without visibly fattening shapes.

### Paint order

Layers are painted **light to dark**. Outlines are usually the darkest colour, so they end up on top, as in the artwork, and their seam strokes are never covered by the fills beside them.

## Output

```xml
<g fill-rule="evenodd" stroke-width="1" stroke-linejoin="round">
  <g id="color-01" fill="#efeef0" stroke="#efeef0">
    <circle id="color-01-001" cx="175" cy="229" r="5"/>
  </g>
  <g id="color-02" fill="#f8e1c2" stroke="#f8e1c2">
    <path id="color-02-001" d="M…Z"/>
  </g>
</g>
```

- One group per colour (`color-NN`), one element per connected region (`color-NN-MMM`), so CSS or JavaScript can select a whole colour or a single region.
- `--drop-background` leaves out the colour covering most of the image border, making a plain backdrop transparent.
- `--ink-color` is ignored; the palette is the image's own.

## Limits

Colour regions are grouped **by colour, not by meaning**: both arms are in the skin-colour group, and a region the artist split into two parts of the same colour is one path. Nothing hidden behind a part exists in the raster, so moving a part reveals a hole. For animation-ready parts, start from layered source art (one image or vector export per part) instead.
