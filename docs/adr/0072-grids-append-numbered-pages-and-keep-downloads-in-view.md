# Grids append numbered pages and keep Downloads in view

This amends the presentation of pages in
[ADR 0040](0040-the-api-is-named-actions-and-a-verdict-is-a-success.md)
and the behaviour of a filtered card after a Download in
[ADR 0068](0068-a-card-offers-one-download-and-carries-its-marks-on-the-picture.md).

## A grid still has an address

The existing offset reads let a shared link open deep in the Catalogue in
one request. Grids now append the next page as the reader approaches the
end. Crossing a page boundary replaces the page parameter in the current
history entry. Back can therefore leave a Preview or a detail in one step.
While the grid is cached, earlier rows give scroll restoration room to
return to the same place. A cold link offers a way back to the start.

A search, sort or filter change selects a different list. Within a list we
keep one card per identity, because a sync can move an item across an offset
between reads. The API still describes a moving list. Refreshing it picks
up changes above the current position. Read failures leave loaded cards
in place and wait for an explicit retry. The Review queue's search picker
appends inside its own scroll area after the person starts a search.

The status choice belongs to the address. Catalogue, Wanted and Library
queries apply it before taking a page. A Site or Actor directory applies it
to the Videos behind a card and passes it on when the card opens. The
Library remains a list of held Videos, so its way to see missing titles
leads to Search. A Review picker is different. prdb supplies its results
and only fab knows the local state. The picker names how many loaded
results match and waits for a deliberate next read after an empty batch.
This keeps a sparse filter from spending the account's request budget.

## The card shows what happened

What's new opens with all offered Videos so people can recognise a Video
they have or have already requested. Ready to download still selects only
Videos whose cards offer Download. A person acting on one of those cards
gets a temporary exception in the current view. The card stays at the
clicked position as a receipt. It is separate from the server's count
and offsets and goes away on leaving the list or changing its filters.

Visible cards and the open Preview refresh their marks in bounded reads
from local rows. A Video can already have a held Quality while a second
one is downloading. An uncertain submission stays marked. Processing
continues after collection while a file for the Video is moving through
Identification and Filing. A file waiting for a Review decision has left
that automatic path.

Download following shares a short-lived snapshot of percentages from its
normal SABnzbd queue response. The key is the local Download identity. A
new poll replaces the snapshot, including on failure or pause. After 30
seconds without an update the value is omitted. No percentage, including
100, advances a Download or becomes part of a backup.

Only a latest failed attempt without another active Download is a failure
to show on the card. An open Review file takes precedence. Link it by file
identity so a person can open an older file, one without a Download or one
in the No match group. A file's identified Video takes precedence over
the Video the Download was originally meant for.

The ordinary card action checks for a held file or active Download before
network requests and again under the single writer before reservation.
This covers stale tabs and a change during the network reads. A deliberate
choice of an exact Release remains available for another Quality.
