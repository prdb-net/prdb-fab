# Continuous grids and Download marks

These checks cover the changes after [0.28.0](ui-audit-2026-12-26.md).
Playwright ran the production frontend in Chromium, Firefox and WebKit with
synthetic artwork and controlled API responses. The host tests used SQLite
and local test transports. No live prdb account, Indexer or SABnzbd job was
involved.

## Checks to repeat

1. In What's new, Search, Wanted, Sites, Actors, a Site, an Actor and Library,
   scroll to the end and back at 390 and 1440 CSS pixels. A list of 61 entries
   took three reads of up to 24 cards, or two reads of up to 48 in Library.
   The last row stopped further reads. At 2400 × 2600 with Compact cards the
   first screen filled automatically and kept the starting address.
2. Fail the first read, then a later read. Retry each. Overlap consecutive
   pages by one row and change search during a delayed response. Check that
   each identity appears once and only the new search remains. With
   IntersectionObserver unavailable, use **Load more**.
3. Open an existing page link, return to the start, then scroll through that
   section again. Step across a batch in Preview and close it with Back.
   Check focus on the last Video. Return from a Site, Actor or Library entry
   with both its link and browser Back. Check the address and scroll offset.
4. Start from the card, Preview and Releases. Delay the answer and check the
   other controls for the same Video. Dismiss the notice, open the Download
   and return while a read is slow. The card should still say **View Download**.
   Exercise queued, unconfirmed, refused, processing and held states. Include
   a Video with two held Qualities and an active Download.
5. In a ready-only grid, start several Downloads and then try the last
   matching Video. Check the clicked positions, count, filter change and
   subsequent pages. In an unfiltered Search of 840 cards, starting from
   card 837 left the grid at 35 page reads. Visible status requests stayed
   within 48 IDs each.
6. In the Review queue, type a search and scroll the result area. Fail an
   append, retry, and move by keyboard past the first 20 results. A new
   search should start at the top. Escape should restore suggestions.
7. On each grid, cross a page boundary. Use **Back to filters** and check
   keyboard focus and the mobile navigation bar. Switch among held, in
   progress and missing Videos. Open a filtered Site and Actor, then return.
   Check **Not held** from Library and old `held=true` and `ready=true` links.
8. Exercise 0%, 57% and 100% with long runtimes and multiple held Qualities.
   Check that a receipt leaves the filters available. Follow a failure
   from Preview and a Review link from a card, then return. Start another
   Download and watch its percentage and a subsequent failure appear.
9. In the Review picker, filter the loaded results and verify that an
   empty batch stops automatic prdb reads. Return to the search field
   from the bottom of the nested list.

The three engines each covered 32 widths from 320 to 2560 CSS pixels in
Compact, Standard and Large. Checks found no overlapping badges or clipped
card actions. axe-core reported no violations on the tested grids, Preview
and picker at 390 and 1440 pixels in Chromium using the WCAG 2.0 and 2.1
A/AA and best-practice tags. Physical devices and screen readers still
need separate verification.
