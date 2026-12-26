# The Dashboard reads local work and Download history

[ADR 0028](0028-downloads-are-a-table-of-their-own-and-the-release-view-answers-for-the-video.md)
left the Dashboard for a later release. The records now suffice to answer the
questions people ask between choosing a Video and opening their Library.

**What's new** stays at `/`. **Dashboard** is an additional destination at
`/dashboard`. It links to the existing work surfaces. **Downloads** owns
individual jobs and their actions. **Status** owns Gaps, Brakes and repairs
([ADR 0018](0018-the-status-page-reads-the-loop-and-a-brake-is-not-a-gap.md)).

## What the figures mean

- A Download attempt is one row in the local Download history. Group by its
  creation time over today and the previous six calendar days in UTC. Count
  all outcomes, including an unconfirmed submission. An empty date has a zero.
  An explicit history reset removes those attempts from the chart as well.
- The outstanding count covers every outstanding Download. The list shows up
  to five, newest first, with their submission state or the last reported
  SABnzbd status. Completed Downloads awaiting collection have a separate link.
- Each Wanted Video counts once. One or more filed Video Files satisfy that
  membership, even when several Qualities are held. A file awaiting a recheck
  still belongs to the Library. An empty Wanted list has no progress bar.
- The Review Queue figure uses the same predicate as the navigation badge
  ([ADR 0069](0069-the-review-queue-counts-what-can-be-decided-and-proposals-are-confirmed-together.md)).
  A file with no match at prdb stays available in its own group.
- Recent arrivals are the first six Library entries in filing order, with
  their distinct Qualities. Artwork uses the local id and entry links use
  the prdb id.

## Reading the overview

The signed-in browser reads `GET /api/dashboard` every 15 seconds while the
page is active. The endpoint reads SQLite and schedules no work. Artwork uses
the existing loader and SFW preference. A failed refresh leaves the previous
reading visible with its timestamp and a retry action.

The figures are derived on demand. They require no new table, scheduled
routine, external API call or Backup field. Individual counts can change
between queries while the workers are filing or collecting a Download.
