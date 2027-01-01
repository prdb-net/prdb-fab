# Catalogue discovery in 0.33.0

These checks extend the [navigation audit](ui-audit-navigation-2026-12-31.md).
Playwright ran the production bundle against the in-process test host with a
fresh SQLite database. The test supplied the completed onboarding state and
empty artwork responses. It seeded 203 Videos, 34 Sites, 38 Actors, six
Library entries, a favourite Site and a favourite Actor. All names and
credits were synthetic. No external account or download service was used.

## Checks to repeat

1. In **What's new**, enable **Fans only**. Select OnlyFans and immediately
   press **Favourites**. Both selections should survive in the URL. On a
   card with four credits, expand **+N** and follow a name. Check the
   platform on the Actor page. Return and follow the Site. Check that its
   default view lists the latest releases.
2. Follow **Active Sites**, change to **Trending**, choose **30 days** and
   **Released**, then switch to **Active Actors**. Check the selected
   period, platform and ordering. Open the first row and compare its count
   with the grid total. Use **Show all videos** and follow the return link.
3. Search for a held title on Fansly. Choose **Not held**, check the empty
   state, then clear filters. The search text stays. Scroll a larger result
   to the second batch, follow a Site and return. Check the address and
   vertical position. Open a Preview and follow a credit.
4. Follow the Site and Actor links on a Library entry. Check that a
   Dashboard credit has its own link beside the Library destination. Open
   the activity lists from each directory. Confirm that no Catalogue Fill
   started. Request one Site fill and check for one POST and visible progress.

## Observations

Each engine checked 25 viewport widths from 320 to 2560 CSS pixels. The
two activity views, the two profiles, What's new, Search and Library ran at
all three card sizes. The two directories ran at Standard size. Across the
575 layouts per engine we saw no horizontal page scroll or off-screen filter
and first-card controls.

The interaction checks passed in Chromium, Firefox and WebKit. All three
restored the second batch at its previous vertical position. The rapid
filter test caught an address update based on the previous render in
WebKit. The updated controls use the current address.

The Chromium axe-core checks covered the filtered landing page, mobile
credits and both activity lists. The expandable credits now include the
visible **+N** in the accessible name. No violations were reported by the
automated WCAG A and AA checks run on those views. Physical devices,
screen readers and live services were outside this audit.
