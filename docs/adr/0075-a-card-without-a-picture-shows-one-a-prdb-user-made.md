# A card without a picture shows one a prdb user made

This amends
[ADR 0061](0061-a-user-preview-belongs-to-one-file-and-is-served-only-while-prdb-still-shows-it.md),
which kept User Previews to the surfaces that ask for them, and the one image
per Video of
[ADR 0030](0030-artwork-is-cached-by-image-id-fetched-for-what-is-pinned-and-on-sight-for-the-rest.md).

## Why

prdb publishes no image for many creator Videos, and users often submit a still
within minutes. prdb's own site shows it. Here the card stayed empty until
somebody opened the Preview, and after that it still stayed empty.

## What a card shows

The image chosen by
[ADR 0027](0027-the-sidecar-and-the-entry-image-are-overwritten-until-they-match-the-catalogue.md)
comes first, always. Where a Video has none, or its URL was found dead, the
first **single** User Preview in prdb's own order stands in. A Sprite Sheet
never does: it is a grid of tiny pictures, not one.

The two populations stay apart in everything ADR 0061 separated them for:

- **The stand-in has its own address**, `/api/artwork/{videoId}/stand-in`. The
  card asks for it only after the ordinary address answered with nothing.
  Browsers keep that first answer for up to a week and a published picture for
  a year, and neither may happen to a picture a moderator can withdraw. The
  stand-in is kept for five minutes. Once prdb publishes an image of its own,
  this address answers with that image, because a browser may still be holding
  the ordinary address's absence.
- **It is served under ADR 0061's rules** from the preview cache, and stops
  with the withdrawal.
- **Nothing is filed from it.** The Entry Image is still copied only from
  prdb's own image. A picture on a screen can be taken back; a file in a
  library that other programs have read cannot.

## How a card gets one without anybody opening a Preview

Asking prdb once per Video without a picture would cost hundreds of requests a
day, nearly all answered with *none*. The change feed already says who has one.
It is global, costs one request an hour, and is in the schedule's reserved
budget.

So a feed row that names a single picture of a Video with no image of its own
now creates Interest. It is the third act that does, after opening a Preview
and filing a file. The list is then read once, in the Bulk lane and from the
`UserPreviews` share. That read stays necessary: a row off the feed is not
shown on the feed's word, because only the filtered endpoints establish that a
picture is public. It also ignores the week an empty answer normally stands,
since the feed has just contradicted it.

Whether a change has been read since is decided by this machine's clock alone:
when the feed brought it here, against when the list was last asked for.

A picture may be submitted before the Catalogue has read its Video. Such a row
is kept, not shown, for a day after it arrived here. Pictures of Videos on Ignored Sites are not
asked for.

A GET still causes no prdb work
([ADR 0018](0018-the-status-page-reads-the-loop-and-a-brake-is-not-a-gap.md)).
Serving a stand-in may fetch its bytes from the CDN, as any picture here may.

## Consequences

- The feed is due as soon as the Catalogue holds a Video without a picture,
  which is almost always. `IdleProfile.ScheduledRequestsAnHour` already
  reserved that hourly request.
- An interest whose picture was served within the last ninety days does not
  expire, so a card somebody still scrolls past keeps its picture.
- An installation that already followed the feed goes back over the last seven
  days once after the upgrade. A Video whose picture is older gets it when its
  Preview is opened.
