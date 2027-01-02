# A card names the best Quality its Releases offer

This adds one mark to the picture of
[ADR 0068](0068-a-card-offers-one-download-and-carries-its-marks-on-the-picture.md),
and shows the Release-name hint of
[ADR 0052](0052-catalogue-downloads-use-a-named-quality-ceiling.md) before a
Download rather than only using it to choose one.

## Why

A card said that a Video could be downloaded, and not whether that was worth
doing. Finding out meant opening the Releases of each Video in turn, which is
the table a grid exists to avoid.

## What the mark says

The **Best Available Quality** is the highest Quality named by a Release that
could be downloaded now. It answers from the same rule as **Download**: a
Release that is password-protected, consumed, not identified well enough or
past the Retry Budget does not count.

It is shortened to three steps, because a grid is scanned and not read: `SD`
for 480p, `HD` for 720p and 1080p, `UHD` for 2160p. The Release view has the
exact Quality.

- **It ignores the Preferred Download Quality.** The ceiling says what the
  button may fetch without asking. The mark says what exists, which is what
  somebody needs to know to go and choose the higher one.
- **No name, no mark.** Where no usable Release carries a Quality tag the
  corner stays empty. Showing `SD` would present a gap in a name as a fact.
- **It carries the Download arrow**, which sets it apart from the Quality
  already held. That one is measured from the file and stands at the top.
- **A running Download takes its place.** What could be fetched matters less
  than what is being fetched.
- **The Library does not show it.** Its cards offer no Download.

## Consequences

- The bounded refresh of
  [ADR 0072](0072-grids-append-numbered-pages-and-keep-downloads-in-view.md)
  now reads the Releases of the cards in view as well. A Release that was
  fetched is consumed, so without this a finished Download would still be
  offered until the page is read again. The card's action is refreshed by the
  same read, so the mark and the button cannot disagree.
- A misleading Release name gives a misleading mark. It decides nothing, and
  the Quality in the Library is still the measured one.
