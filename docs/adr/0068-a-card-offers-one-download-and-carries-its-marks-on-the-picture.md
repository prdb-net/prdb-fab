# A card offers one Download, and carries its marks on the picture

Every browse surface shows the same card. On its picture are the Wanted mark,
what is already held or downloading, and the Runtime; beneath it the title, the
Site and the date; and beneath those one action and a menu. The action is
highlighted only when it is **Download**.

This amends [ADR 0012](0012-the-library-shows-only-what-is-held-and-the-release-view-is-one-table.md)
in three places. That a card differs between surfaces only in its source is
unchanged, and is what this record holds the surfaces to.

## Why the card has an action at all

ADR 0012 kept actions off the grid because an action that spends bandwidth does
not belong where people scroll past. Direct Download arrived on the card anyway,
and going through a table for the ordinary case turned out to be the greater
cost. What stays of the objection is that the button must not be mistaken for
anything else, so it is the only thing on the page that is filled with the
accent colour. Looking for a Release, opening a Download and opening the Library
are quiet buttons in the same place.

A card in the Library has nothing to download, and so has no action, only the
menu. **Find another Release** is in it: useful, rare, and not worth repeating
under every picture of something already held.

## Why the marks are on the picture

A Wanted button in the row beside Download made two buttons of equal weight out
of two acts of very different weight, and left neither enough room on a phone.
On the picture it is in the same corner on every card, on a Site and an Actor as
well, where it is the Favourite.

The two marks look different because they mean different things: Wanted is a
bookmark, on one Video; Favourite is a heart, on a Site or an Actor. One symbol
for both was read as one list.

## Why Runtime is on the card

ADR 0012 left it to the entry page and to an overlay on hover. There is no hover
on a phone, and length is one of the few facts that decides between two Videos
nobody has seen. In the catalogue it is the Consensus Runtime of
[ADR 0031](0031-the-consensus-runtime-is-shown-beside-the-files-own-and-still-decides-nothing.md),
absent when prdb has none; in the Library it is still the held file's own.

## Considered options

**The actions appearing on hover**, leaving the grid as pure artwork. Rejected
because it hides them entirely from touch and from anyone who has not yet moved
a pointer over a card.

**A card per surface**, with Site and Actor pages leaving out the actions. That
is what had happened, and it meant that the same Video could be downloaded from
one list and not from another, for no reason anybody could see.

## Consequences

- A surface hands Videos to one grid and chooses nothing else about them. A new
  state or action is added to the card once.
- *Ready to download* means that the card offers **Download**. The filter and
  the button answer from the same rule, so the filter never returns a Video
  whose card says something else.
- A mark that could not be passed on yet is said in one quiet line and retried.
  Only a refusal that a person has to act on is presented as an error.
