# Navigation, cards and Download history

These checks extend the [continuous grid checks](ui-audit-grids-2026-12-26.md)
for 0.31.0. Playwright ran the built frontend with synthetic pictures and
controlled API replies. Download actions used a local fixture. No live prdb,
Indexer or SABnzbd account was involved.

## Checks to repeat

1. Open **More** at 390 and 1440 CSS pixels. Check that the links complement
   the visible navigation, that Tab and Shift+Tab wrap within the dialog and
   that Escape returns focus to its button. Sign out and verify that the
   navigation and its count requests stop.
2. Change the card size and reload. Enable SFW, reload, and check artwork on
   both the grid and Downloads. Step to the next Video in Preview and close
   with Escape. Open a card menu with the keyboard, check the screen edges
   and close it. Scroll down and use **Back to filters** with the status row
   pinned. Focus should land on the selected button or the phone's select.
3. Combine sort, status and Favourites. Search for a title among Favourites
   and verify the request and URL. Filter the Library by Quality. Start a
   Download from **Ready to download** and check that its card stays in place
   with **View Download** and that the navigation count updates.
4. Follow **Outstanding Downloads** from the Dashboard. Check the percentage
   against the card. Select a row, preview **Stop following**, cancel it and
   open the detail pane. Cancelling must send no stop request.

## Coverage

Chromium, Firefox and WebKit each covered 35 widths from 320 to 2560 pixels.
The six grids (What's new, Search, Wanted, Library, Sites and Actors) ran in
all three sizes. Downloads, Dashboard, Review queue and Operation log ran at
each width. Long titles, multiple held Qualities and an active Download fit
without overlapping badges, clipped primary actions or horizontal page scroll.

At 390 × 844, axe-core flagged a card menu at the end of the scroll. Its
bounding box was entirely behind the sticky header. Tab and Shift+Tab brought
the focused controls into view in all three engines. Physical devices and
screen readers still need separate verification.
