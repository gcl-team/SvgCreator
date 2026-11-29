# Enclosed regions

**Goal:** a drawing split into its parts, like a colouring book: the drawn lines as one layer, and every area the lines enclose (a strand of hair, an eye, a sleeve) as its own filled shape underneath, in that area's colour. Each part is one SVG group a script can animate.

Code: `RegionTracer.cs`. Enabled with `--mode Regions` (`ExtractionMode.Regions`).

```mermaid
flowchart LR
    A[RGB] --> B[Ink<br/>as Lines mode]
    B --> C[Flood-fill areas<br/>4-connected]
    C --> D[Merge slivers<br/>--split-colors only]
    D --> E[Colour = interior mean]
    E --> F[Grow 2 px under ink<br/>trace + fit]
    F --> G["&lt;g id=region-NNN&gt; …<br/>&lt;g id=ink&gt;"]
```

Compared with [Colour Regions](Colour-Regions.md) mode: no gradient banding and no anti-aliasing slivers, because each area gets **one** colour and its edges are hidden under the ink. On a 10-colour test mascot: 12 regions + ink, 7.9 KB, versus 64 shapes and 9.5 KB in Colors mode.

## Finding the areas

The ink comes from [line extraction](Line-Extraction.md), exactly as in Lines mode. The areas are the connected components of everything that isn't ink, flood-filled with **4-connectivity**. Ink is traced 8-connected, so a line drawn as a diagonal staircase of pixels still seals: two areas touching only at a pixel corner across it stay separate.

Areas smaller than `--min-area` (gaps inside thick lines, specks) become ink.

## Pitfall: borders that don't close

An area is only separate if lines enclose it all the way round. On the test mascot, blush painted over the face outline and a mouth whose top edge was never stroked let the face, cheeks, mouth and body leak into **one** region, coloured with their blend. The tracer is right: the lines really are open. Remedies:

- **Close the lines in the source art** (best). Adobe Animate's paint bucket "close large gaps" setting shows where fills leak.
- **`--split-colors`:** a change of colour (after reducing to `--colors` flat colours, as in Colors mode) is a border too. This separates highlights, blush, and hair against skin that have no line. Its cost is that gradients split into bands, one region per band.

### `--split-colors` pitfall: slivers along every line

The anti-aliased band beside each line has blend colours of its own, so splitting by colour turned it into dozens of thin regions (about 40 on the test mascot). A region is a **sliver** when under a quarter of its pixels have all four neighbours inside it. Each sliver joins the solid region it shares the most border with, or becomes ink if it touches only ink. The test mascot went from 55 regions to 12.

With `--split-colors`, the [colour-edge](Colour-Edges.md) lines are switched off. Colour borders already separate regions, and those lines only added stray dashes where they didn't close.

## Colour

Each region is filled with the mean colour of its **interior** (pixels whose four neighbours are in the same region), which skips the anti-aliased fringe. A single-colour region gets exactly its source colour. A gradient region gets its average.

The ink layer's colour is the mean of the darker half of the ink pixels, again to skip anti-aliasing toward the fills.

## Hiding the seams

Each region is traced on its own, inside its bounding box (so a region costs only its own size), after growing it **2 px into the surrounding ink** and never into another region. Its fitted edge then lies under the line painted on top, so no seam stroke is needed (unlike Colors mode). Two pixels covers the curve-fitting error at the default `--tolerance` and stays inside typical line widths. Lines thinner than that can show a region's edge peeking through.

## Output

```xml
<g fill-rule="evenodd">
  <g id="region-001" fill="#7ec8c8"><path d="…"/></g>   <!-- largest first -->
  <g id="region-002" fill="#f2a65a"><path d="…"/></g>
  …
  <g id="ink" fill="#2b2235"><path d="…"/>…</g>          <!-- always on top -->
</g>
```

- Regions are numbered by size, largest first, which is also their paint order. The ids are positions, not names. Renaming them (`region-007` → `eye-left`) is a manual step.
- `--drop-background` drops the largest region touching the border **and every region within RGB distance 30 of its colour**, since the backdrop is often cut into pieces (the gap between an arm and the body). An enclosed part that happens to match the backdrop colour is dropped too.

## Limits

As with any trace of a flat image: parts are what the lines enclose, not what they mean (a sleeve and the hand drawn inside one closed line are one region), and nothing hidden behind a part exists, so moving a part reveals a hole.
