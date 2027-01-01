# A Video arriving at a Site has that Site's Releases asked about again

This extends the backwards half of Screening in
[ADR 0023](0023-nothing-local-identifies-anything-and-a-pre-name-is-only-a-reason-to-ask.md)
from Videos somebody wants to every Video, for one kind of Release only.

## What went wrong

A Release is often on an Indexer before prdb has its Video. prdb then answers
with the Site and no Video, a Site-Only Match. Once the Video exists, the same
question has a better answer, and nothing here asked it:

- Backwards Screening runs for **pinned** Videos. A Video nobody has marked yet
  is not one, and it cannot be marked from a Release it is not shown with.
- The daily renewal
  ([ADR 0050](0050-the-recent-window-keeps-ninety-days-prepared-without-user-action.md))
  waits 23 hours from the last answer.

So for most of its first day a new Video said it had no Release, while the
Release sat in the cache under the right Site. The first day is when people
look.

## The decision

When a Video arrives in the Catalogue, or its Site, title or release date
changes, or prdb brings back one it had taken away, the Releases held as Site-Only Matches of that Site go back to
Identification.

**No names are compared.** For a pinned Video the title is the reason to ask.
Here prdb has already said the Release belongs to the Site, so the Site is the
reason, and a title that the scene spells differently is not missed. prdb stays
the only one that names a Video.

Four bounds keep this cheap:

- **The answer must be older than the Video's last change at prdb.** A younger
  one already took the Video into account. Filling an empty Catalogue, and
  reading back an old Video that was evicted, therefore ask nothing. An hour is
  allowed for the two clocks disagreeing.
- **The Release must not be older than the Video**, give or take two days
  between time zones and early posts.
- **The Release must be inside the Indexers' initial 30 days**, the same span
  the daily renewal covers. Copies of the same title go along whatever their
  age, because Identification gives all of them one answer.
- **Ignored Sites are left out**
  ([ADR 0070](0070-a-site-is-ignored-here-and-its-videos-are-no-longer-offered.md)).

The retained answer and its freshness proof go along, so prdb can say
*unchanged* without walking its ladder again.

## Where the state lives

A time on the Video, set by the write that brought the new fact and cleared in
the same commit that resets the Releases
([ADR 0032](0032-a-routine-with-a-work-set-is-due-when-the-set-is-not-empty.md)).
It is set while work is owed, so rows from before this decision owe nothing
and an upgrade does not ask about the whole cache.

## What stays as it was

- A Release prdb could not place at all waits for the daily renewal. There is
  no Site to hold a new Video against, and comparing names for every Video is
  the cost ADR 0023 avoided by looking only at pinned ones.
- A Release prdb places at the wrong Site is not helped by this either.
