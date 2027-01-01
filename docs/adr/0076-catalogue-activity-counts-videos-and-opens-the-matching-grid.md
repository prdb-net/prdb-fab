# Catalogue activity counts Videos and opens the matching grid

This amends the placement of Actor names in
[ADR 0012](0012-the-library-shows-only-what-is-held-and-the-release-view-is-one-table.md)
and the metadata on the common card in
[ADR 0068](0068-a-card-offers-one-download-and-carries-its-marks-on-the-picture.md).
It extends [ADR 0054](0054-an-actor-catalogue-fill-is-explicit-bounded-and-durable.md)
to Sites and adds ways into the grids of
[ADR 0072](0072-grids-append-numbered-pages-and-keep-downloads-in-view.md).

## What a filter means

**Fans only** uses the Site's Platform key. It accepts OnlyFans and Fansly,
together or separately. Titles, Networks, account handles, links and Actor
credits cannot establish a Platform. A missing key still leaves a Video
available in the ordinary lists. Filtering takes place before counting,
ordering and paging, independently of status and Favourites.

People browsing a grid can follow a credit without opening each Preview.
Show two Actor names where space permits and one on phones. A count expands
the remaining credits in place. The date follows the selected order so a
recently added older Video can be recognised as a new arrival.

Names under a Video use prdb IDs. A Site opens its latest releases. An Actor
opens their latest releases across Sites and keeps a selected Platform.
A title search stays with the originating grid. A batch of cards gets its
credits in one local read, including in the Library.

## What an update means

An active Site or Actor has at least one current Video in the chosen period.
By default the event is the Video's creation at prdb. **Released** uses its
Release Date and excludes undated Videos. An edit, another Release of the
same Video, and a file entering the Library are not additional events.
A Site owns a Video once and the credit table has one row per Video and
Actor. Two credited Actors each receive one count. On a ranking the
**Favourites** filter selects the owners to rank. A Video can count for
a favourite Actor even when its Site is outside Favourites.

The period spans one, seven or thirty UTC calendar dates ending today.
**Trending** ranks positive differences in counts against the immediately
preceding period of equal length. This gives an Actor with no previous
Videos a defined result. Today's count is provisional. Equal differences
are ordered by current count, most recent event, then local ID. For a
multi-day period the bars show the current dates from oldest to newest.

A deferred SQLite transaction
keeps the page totals, ranks and bars on one snapshot while Sync writes.
Only Trending compares both periods for every owner. The ordinary ranking
looks up the previous totals alongside the daily counts for the page.

Both lists use the local Catalogue, including the existing rules for ignored
Sites. Withdrawn Videos and Sites do not contribute. The Recent Window follows
creation at prdb, so the release-date view has no completeness guarantee.
Opening a row carries its UTC end date, period, date basis, Platform and
status into the same selection on a profile. Later sync or a status change
can still change a count. **Show all videos** restores the profile's default
view. Only the full recent list advances an existing What's new checkpoint.

## What opening a profile costs

Reading a grid or a ranking schedules no Catalogue Fill. The explicit action
on a Site uses the same governed Bulk work as on an Actor. Each has its own
target, resume position and pins. Each turn asks for one page of up to 100
Videos ordered by Release Date and reads details in batches of 50. Five list
pages bound the result. A repeated click during a fill observes the same work.
A later request replaces only this owner's result. The existing Actor tables
and pending work survive the upgrade.
