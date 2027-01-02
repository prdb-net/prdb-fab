# How prdb-fab works

The detailed behaviour behind catalogue browsing, downloads and library filing.
For installation, start with [Running in Docker](running-in-docker.md); for a
quick overview, see the [README](../README.md).

## Catalogue and browsing

It reads prdb, on its own, and keeps what it reads: the videos prdb publishes,
the sites and actors behind them, your wanted list and your favourites, and one
picture per video. **What's new**, **Search**, **Sites**, **Actors** and
**Wanted** show that catalogue. Wanted and Favourite actions are written to
prdb through the same governed connection used by the background sync.

If prdb publishes no picture of a video, its card shows a still a prdb user
submitted, if there is one. A new still can take an hour or two to appear
after prdb has approved it. Stills from before you installed fab appear once
you have opened the video's Preview. If prdb withdraws the still, the card
loses it too. fab never copies it into your Library.

Scroll near the end of a grid to load more cards. **Load more** also works
with the keyboard. If the next read fails, the cards you have stay in place
and **Try again** repeats that read. A shared link opens at the saved section
of the list. **Back to start** keeps the same search and filters.
The status filters stay at the top as you scroll if the screen is tall
enough. Use the floating arrow to return to the full controls. On phones
the arrow appears above the navigation bar, and you can choose the status
and card size from menus.

Choose **In Library** for Videos you hold, **In progress** for queued,
downloading and processing Videos, or **Not held** for Videos you neither
hold nor have on the way. A Video can match both of the first two filters.
Select **All videos** to clear the status filter, or click the active
filter button again. On **What's new** and **Search**, **Favourites** limits
the results to Videos from your favourite Sites or Actors.
The counts in Sites and Actors
follow the filter, and opening a card carries that choice into its Videos.
Inside the Library, **In progress** shows additional copies on their way.
**Not held** opens Search with the same title text.

**What's new** includes Videos already in your Library and Videos on their
way there. Choose **Ready to download** to see only Videos you can start
from a card. Starting one leaves the card where you clicked, even if it no
longer matches that filter. The count still reflects the matching Videos.
Changing the filter or leaving the list clears these extra cards.

### Find videos by platform, Site or Actor

Select **Fans only** in **Search** or **What's new** for OnlyFans and Fansly.
Use **Both platforms** to narrow the list to just one. fab uses the platform
prdb records on the Site. A matching word in a title, handle or Actor link
does not qualify a video. You can combine the platform with a title search,
video status, **Favourites** and any available sort order.

Select the Site or an Actor under a video to open their local videos, newest
release first. **+N** reveals the remaining credits. Selecting the picture
or title still opens the Preview or Library entry. The Actor page keeps a
platform selected on the original list. Choose **Recently added** to order
by the time prdb added a video. Use the back link to return to the same
list, filters and position.

A profile shows what fab knows locally. To extend it, choose **Load latest
500 Videos**. fab asks prdb for up to 500 videos by release date in the
background, even if you leave the page. This reads catalogue details only.
A later request replaces the set kept for that Site or Actor. Other videos
in the local Catalogue remain visible.

### Find active Sites and Actors

From **What's new** select **Active Sites** or **Active Actors**. The same
views are linked from **Sites** and **Actors**. **Most videos** ranks the
last seven UTC calendar days including today. Choose **Today** or **30 days**
to change the period. The bars run from the oldest day on the left to today
on the right. **Trending** lists only increases and ranks them by the number
of extra videos compared with the preceding period of equal length. Today's
total is still growing.

- **Added to prdb** uses the time prdb created the video. A metadata edit,
  an additional Release or a local download does not add to the count.
- **Released** uses the video's release date. Videos without one are omitted.
  Both views use the local Catalogue. Its recent coverage follows additions
  to prdb, so release-date totals can be incomplete.
- A video counts once for its Site and once for each credited Actor. The
  usual rules for ignored Sites apply. **Favourites** limits this list to
  favourite Sites or favourite Actors respectively.

Select a row to see the videos counted for those dates, platform and status.
**Show all videos** clears these limits and returns to the newest releases
for that profile. Browsing these lists leaves the new-video counter alone.

### Video status and actions

The card and Preview show **Queued** or **Submitting** while fab hands the job
to SABnzbd, then **Downloading** once SABnzbd accepts it. **Unconfirmed**
means fab could not tell whether SABnzbd received the job. Use **View
Download** to check it. **Processing** covers the wait for collection,
identification and filing. **In Library** shows the best Quality you hold
and how many others you have. If another version is on its way, both marks
stay visible. To request a specific alternative, open the card menu and
choose **Find another Release**.

The label with the download arrow at the bottom left of a picture is the best
Quality you can download now: **SD** is 480p, **HD** is 720p or 1080p and
**UHD** is 2160p. fab reads it from the names of the matched Releases, so it is
a claim until the file has arrived and been measured. Without a label, no
Release can be downloaded or none of their names says. The label ignores your
Preferred Download Quality, and **Download** still keeps to it: a card can
say **UHD** while the button fetches 1080p. Choose **View Releases** to take
the higher one. While a Download is running its progress takes this place. The
Library shows only what you hold.

When SABnzbd reports a percentage, you can see it on the picture, in
Preview, on the Dashboard and in Downloads. A full 100% still means the
file may need processing. Open the
warning on a card to inspect the failed Download or go straight to the
file in the Review queue. In the queue's Video picker, status filters
apply to loaded results. If a batch has no matches, use **Load more**
to ask prdb for the next one.

Wanted changes are checked at a target interval of **30 minutes on Basic/Plus**,
**15 minutes on Premium**, and **5 minutes on Ultra**. The active package is read
from prdb at key verification and refreshed daily and after restart. Unknown or
missing packages use thirty minutes; multiple packages use the fastest target.
Polling is slowed automatically when the API-reported hourly or rolling monthly
budget cannot sustain the schedule. Status shows both the target and the
budget-adapted Wanted interval. Backlog pages continue after ten seconds.

## Indexer search and identification

Each enabled indexer is also walked continuously. Releases enter a local,
disposable cache, are screened against the catalogue, and prdb is asked to
identify their names. The Catalogue keeps ninety days prepared. Indexers prove
14 days first, target 30 days, and extend optionally up to 90 only when budgets
allow it; Identification follows that working set. All of this runs without a
page first being opened. A shared **Releases** table opens from
all four browse surfaces and shows the Indexer, size, first seen time,
Identification State, Confidence and `matchedBy`. Ambiguous answers remain
Candidates and a Site-Only Match remains a Site — neither is presented as a
Video.

The browser never turns a page load into an indexer query. **Search Indexers**
is an explicit Video action: it records durable work, and the ordinary
scheduler queries all enabled Indexers or one selected Indexer while the page
shows progress. New results pass through prdb Identification before becoming
downloadable. Every other page search and refresh reads only local state. Each Indexer Cache is
bounded at **100,000 Releases**; the oldest examined Releases nothing points at
are evicted first, while Recent Window, unseen or still-wanted rows are never
discarded to hold the ceiling. The cache may exceed its ceiling when protecting
those rows requires it.

## Background sync and request budgets

Each newly added Indexer starts with a **1,000-request Daily Query Budget**.
Head polling every fifteen minutes and the measured cost of the newest **14
days** have protected capacity. A fresh installation proves those 14 days first,
then extends to its initial **30-day target**. Optional history up to 90 days
runs only from surplus Indexer budget and downstream prdb capacity. Wanted Sweep
and Manual Search take precedence over optional history, with reservations based
on actual bounded search demand. Existing older cache rows are retained.
Resumed pages overlap and verify a Release identity anchor because Newznab
offsets move as its results change. An interrupted pass resumes; an absent
anchor restarts its proof without dropping cached data.

The prdb Governor reads both **hourly and rolling monthly account-wide budgets**,
including use by other clients. Background Identification and repair are paced
below essential account/file work; an oldest-slot expiry never resets a full
allowance. Current inline Video details and exact-input answer reuse reduce
metered requests. Identify answers survive interrupted detail reads. Catalogue
scope remains ninety days: a resumable full-document baseline hands off to
Video changes, avoiding repeated daily discovery while coverage is current.
Older servers keep governed summary/detail repair. Retained Identification
answers use optional server freshness proofs, with conservative fallback on
expiry or missing support. Validation still costs ordinary quota; six-hour
default proofs cannot avoid a 23-hour daily re-identification. A new or
corrected Video does not wait for that: the recent Releases prdb could only
place at its Site are asked about again as soon as the Catalogue has it. Routine
revalidation covers the 30-day Indexer
working set and wanted older matches. Status shows actual 14/30/90 proofs,
remaining distinct inputs, request/byte costs and the reason work waits. It
reports an unsatisfied minimum or a measured capacity shortfall; incomplete
optional history alone is healthy. See [the measurement recipe](sync-measurements.md).

## Status and scheduled work

**Status** lays the whole unattended loop out as Sync (prdb), Sync (Indexers),
Match, Decide, Download and File. Its headline counts only **Gaps** that need a
repair. A **Brake** explains work that is deliberately held by a configured
gate or budget and links to that choice without calling it broken. The liveness
line shows the last file filed, Download started or Release cached. The page
polls local state every five seconds; opening it never contacts prdb, an Indexer
or SABnzbd.

Every scheduled routine can be made due with **Run now** from Status. This is a
request to the normal scheduler, not a second execution path: the Governor,
daily Indexer query budget and empty work set still win, and the accepted,
deferred or refused answer remains visible beside the routine.

## Downloads and retries

On a Catalogue card, **Download** immediately chooses the preferred highest
Quality available and submits it to SABnzbd; its overflow menu still opens the
Video's Releases table for an exact choice. The card is the same on every list,
a Site's and an Actor's own pages included. The bookmark on its picture marks
the Video Wanted; the heart on a Site or an Actor marks it as a Favourite.

A Site can be ignored from the menu of one of its Videos or on its own page.
That is written to your prdb account, which removes the Site from your
Favourites and its Videos from your Wanted list; unignoring does not bring them
back. Its Videos are then left out of What's new, Search and the Actors' pages,
except those in your Library or being downloaded, and none is downloaded
automatically. Its Releases are no longer kept up to date either; to download
one of its Videos anyway, search the Indexers from its Releases first. **Sites →
Ignored** lists every Site you ignore.

**Settings → Downloads** sets the highest Quality and lower-Quality fallback
ladder used by that direct action. Because Newznab has no dependable Quality
field, common Release-name tags are used as hints and an unlabelled Release is
the final fallback. From the Releases table, **Download** fetches that exact
NZB and submits it to the configured SABnzbd category. The choice is recorded
before the remote write. prdb-fab then polls SABnzbd, shows its own
Outstanding, Completed and Failed state under **Downloads**, and automatically
tries the next ranked, unconsumed Release after a release failure, as long as
the Video is still Wanted. Such a retry never goes above the highest Quality
set here. Each Video has a budget of three Download attempts;
its Release view shows the spent attempts, the next choice, and a confirmed
reset of that Video's local history.

## Wanted automation

Fresh setup offers **Recent Wanted autopilot** after inventory and a previewed
import of the existing collection. It freezes the newest 100 eligible missing
Wanted Videos released within 90 UTC calendar dates, then admits new recent
Wanted intent. The initial selection is never refilled, and unknown/future dates
are excluded. All enabled Indexers participate. Existing installations adopt
this workflow explicitly in **Settings → Automation**.

Custom rules remain independent permissions for broader Wanted acquisition.
Turning off the supplied policy leaves custom rules unchanged. Every automatic
submission rechecks collection readiness, Wanted, held files, candidate holds,
Confidence, retry budget and the unfinished-Download cap (20 by default).
See [Automation safety](automation.md) for the collection decisions, limits and
Wanted-removal behavior.

## Filing, review and cleanup

When SABnzbd reports Completed, prdb-fab collects supported Video Files,
identifies each one, and files allowed matches into
`<Site>/<Site> - <date> - <Title>/`. Moves within one filesystem are renames;
cross-filesystem moves copy to a hidden temporary file, compare every byte,
rename it into place, and only then delete the source. The entry receives
`movie.nfo` and cached `fanart.jpg`; catalogue repair keeps those two files up
to date without renaming a recorded Video File.

Anything that cannot safely proceed waits in **Review queue** with its evidence
and one reason. Files prdb names one Video for come first, with their frames
beside that Video, and can be confirmed together, a page at a time. Files with
several possible Videos and files that conflict with the Library are decided one
by one: choose the Video, Replace, or File as only copy. Every row can be
dismissed or its exact Video File deleted. Files prdb names no Video for, or
whose quality could not be read, are kept under **No match** and are not counted
as waiting; search prdb there to name the Video yourself. prdb is asked again
about the files it did not know, first after a day and later once a week. As
soon as it names a Video, the file is filed or moves to the files to confirm.

**Library** shows only held entries and their qualities, and **Operation log**
exposes the immutable Filed, Replaced, Deleted and Tidied acts.

After all Video Files in a directory-shaped SABnzbd storage have reached a
decision, tidy-up removes only `.nfo`, `.par2`, `.sfv`, `.srr`, `.url`, `.txt`,
`.jpg` and `.png`, then empty directories. The setting is enabled by default.
Unknown files remain, and the parent directory of single-file storage is never
tidied.

## Reporting and published previews

Reporting under **Settings → Reporting** is on by default and has three
independent switches. Fulfilment reporting sends a wanted Video id, whether it
is held, when it was filed and the highest truthfully expressible quality.
Confirmed-assignment reporting sends the exact file metadata a person approved
in the Review Queue: Video id, osHash, size, filename, Release name and available
runtime, dimensions and codec. Turning either switch off makes no outbound
report for that channel; pending differences remain local, and reports prdb
already accepted are not retracted. See
[Privacy and outbound data](privacy.md).

The third switch is the only one whose payload strangers see: **published
previews** submits a scrubbing sheet generated from a filed Video File, which
prdb shows under that Video after moderation. Nothing is generated or sent until
the form saying what it publishes has been saved once, and prdb offers no
retraction for a submission it has accepted. Only files filed from then on are
published automatically; the Library you already hold is published only by
asking, from **Settings → Reporting → Published previews**, which is also where
an upload whose outcome could not be established is decided. See
[Publishing previews](publishing-previews.md).

## Control over SABnzbd

The SABnzbd boundary remains exact: **prdb-fab never calls SABnzbd retry or
delete**, and *Stop following* changes only the local record. Removing a Video
from Wanted abandons its unfinished automatic Download locally, does not retry
it, and leaves the SABnzbd job and anything already filed untouched.

## Further reading

- [Backup and restore](running-in-docker.md#backup-and-starting-a-container-from-one).
- [Sync measurements](sync-measurements.md).
- [Domain glossary](../CONTEXT.md) and [architecture decisions](adr/).
- [Contributing and local development](../CONTRIBUTING.md).


## Checking and returning Library files

The line above the Library's pictures says how many files are not confirmed.
Opening it offers **Recheck unconfirmed files** and **Recheck all Library
files**. The existing background pass works through the files and updates the
counts. A file remains held during and after an unsuccessful check: a missing
mount never triggers replacement Downloads.

Under **Settings → Library → Collection preparation**, the storage estimate
counts remaining cross-filesystem copies (and unknown filesystems) conservatively.
It is a current capacity hint, not a reservation. Copying checks capacity again;
ordinary write failures still wait and retry without losing the source.

**Return imported files** previews current paths and the recorded original
paths. Choose files or approve the entire preview across its pages. Each return
is verified again, never overwrites an occupied path, and continues after a
restart. Resolve conflicts at the original path to let waiting returns retry.
The Operation Log records each completed return. Other qualities remain held;
prdb Fulfilment is not automatically retracted.

Automatic acquisition waits throughout returns and remains paused afterwards.
Use **Resume automatic acquisition** only when ready: returned Wanted Videos may
then be downloaded again. After restoring a Backup, review every unfinished
return path and use **Confirm restored return paths** before processing resumes.
Scan Directory paths outside the two configured storage roots remain absolute
in the Backup and must still be mounted at those paths.

## Notifications

**Settings → Notifications** accepts an HTTP(S) webhook URL. Notifications are
off until enabled. The receiver must accept JSON POSTs, for example:

```json
{"source":"prdb-fab","state":"Attention needed","stages":[{"stage":"download","gaps":1}],"reviewFiles":3}
```

`reviewFiles` counts the files waiting for a decision, without those under **No
match**. The state becomes `Recovered` when no current Gaps and no such files
remain.
Brakes are excluded. Only changed states are delivered, with at least 30 minutes
between successful messages. Failure is visible in Settings and Status and is
retried. A crash after the receiver accepts a message can cause a duplicate;
receivers may use the `Idempotency-Key` header to suppress it. No Video titles,
Indexer names, file paths, artwork or API keys are included. The configured URL
is sensitive and is carried in the Backup. Restore observes conditions anew.
