# prdb-fab

The language of a self-hosted tool that finds content on Usenet indexers, has
SABnzbd download it, and builds a sorted library out of what arrives, using
prdb as its only source of metadata.

## Language

### From prdb

**Video**:
The single scene prdb catalogues, and the unit everything here is organised
around.
_Avoid_: Scene, Title, Movie, Clip

**Site**:
The producer a video was released by.
_Avoid_: Studio, Label, Network

**Actor**:
A person credited on a video.
_Avoid_: Performer, Star, Model

**Wanted Video**:
A video the user has marked as one they want to have. prdb holds the account
preference; after a manual Download, fab may already show the durable desired
state while its governed write to prdb is still pending.
_Avoid_: Watchlist entry, Request, Wish

**Favourite**:
A site or an actor the user follows. prdb holds the account preference, and fab
writes a person's change there before projecting it locally.
_Avoid_: Subscription, Follow

**Fulfilment**:
The report to prdb that a wanted video is now held, and at what quality. It is a
claim about the library entry rather than about any one file, and it understates
where prdb's coarser scale cannot express what is held.
_Avoid_: Completion, Satisfaction

**Confirmed Assignment**:
A person's answer to which video a file is, given in the review queue — chosen
there, or a Proposed Video confirmed — and kept
as a record of its own. It is what prdb cannot work out for itself, and it
outlives the entry that produced it.
_Avoid_: Submission, Vote, Contribution

**osHash**:
The hash computed from a file's size and its first and last 64 KiB, which
identifies that exact file whatever it has been renamed to.
_Avoid_: File hash, Checksum

**pHash**:
The hash computed from a video file's frames, which describes what the picture
looks like rather than what the bytes are.
_Avoid_: Perceptual fingerprint, Visual hash

**Pre-Name**:
A scene release title prdb records for a video. A video may have several or
none, and the same title is what an indexer names a release after.
_Avoid_: PreDB entry, Scene name, Release title

**Consensus Runtime**:
The runtime prdb publishes for a video: a median across the files it holds,
with the spread saying how far those files legitimately disagree and a count
saying how many stand behind it. A property of the video rather than of any
file, and never compared against one automatically — nothing here refuses a
file for disagreeing with it.
_Avoid_: Duration, Expected runtime, Reference runtime

**User Preview**:
A picture a prdb user submitted for a video, made from one specific file and
carrying that file's osHash. Either a single still or a Sprite Sheet with a
paired WebVTT. It may or may not be linked to a video, it is moderated, and it
can be withdrawn and restored — none of which is true of the images prdb
publishes itself, which is why it is a second population rather than more of
the same one. A single still also stands in on the card of a video prdb
publishes no image for.
_Avoid_: User image, Submission, Contribution, Screenshot

**Sprite Sheet**:
One image holding a grid of equally sized tiles, one per timestamp, with a
paired WebVTT saying which tile belongs to which second. The form a timed User
Preview arrives in, and the form the tool writes one back out in.
_Avoid_: Contact sheet, Filmstrip, Montage, Trickplay, Atlas

**Moderation Visibility**:
Whether prdb currently shows a User Preview. Not a property of the picture and
not permanent: a withdrawn preview stops being served here and a restored one
becomes usable again under the same id. Distinct from a dead image URL, which is
about the bytes and, for the images prdb publishes itself, permanent.
_Avoid_: Approval, Status, Visibility flag, Deleted

**Preview Publication**:
A Sprite Sheet this tool made from one Video File, submitted to prdb as a User
Preview, and what became of that submission. The only thing the tool sends that
strangers see, and the only one prdb offers no retraction for — so *submitted*
is as far as it ever claims until a read endpoint shows the row back. A
submission whose outcome never arrived is **uncertain** rather than failed, and
an uncertain one is never sent again by itself: prdb publishes no idempotency
key, and a row in moderation is invisible to every endpoint that could be asked
about it.
_Avoid_: Upload, Contribution, Share, Sync

**Library Preview Request**:
One person's explicit, bounded ask that the Video Files the Library already
holds be given Preview Publications. The only thing that ever selects the
existing Library: starting up, upgrading, enabling the switch and restoring a
Backup each select nothing, and a request is shown the count and what publishing
sends before it is made. It can be paused, which holds its work and gives
nothing up, and cancelled, which gives up what has not left and takes back
nothing that has. It carries no list — what is left to take up is read off the
publications already recorded — so asking twice never publishes a file twice.
_Avoid_: Backfill job, Batch, Migration, Bulk upload, Queue

### Indexers and acquisition

**Indexer**:
A Usenet search service the user has configured, queried through its
Newznab-style API.
_Avoid_: Tracker, Search provider, Source

**Usenet Provider**:
The service the articles are actually fetched from, held by SABnzbd rather than
by this tool. Never shortened to "provider" alone.
_Avoid_: Provider, Server, Host

**Release**:
One named package an indexer offers, identified by that indexer together with
the indexer's own ID for it. The same package offered by a second indexer is a
second release.
_Avoid_: Item, Result, Post, Grab

**NZB**:
The file that tells SABnzbd how to fetch a release.

**Indexer Cache**:
The copy of the releases the indexers offer that the tool holds locally. Only
ever added to, bounded, and disposable — it can be thrown away and refilled,
which is what separates it from the library.
_Avoid_: Local index, Release database, Mirror, Corpus

**Indexer Walk**:
The routine that pages an indexer's newest releases into the indexer cache. It
sees only what is new, which is why the wanted sweep exists beside it.
_Avoid_: Crawl, Poll, RSS sync, Scrape

**Daily Query Budget**:
How many requests one indexer may be sent in a day, set by the user rather than
discovered, because a Newznab quota belongs to their account and most indexers
report nothing about it. Never prdb's rate limit, which is read from a response.
_Avoid_: Quota, Rate limit, Cap

**Watermark**:
How far an indexer walk has already come, and therefore where it stops asking.
Made of a post date together with a release identity, because either alone
stops too early. It says nothing about what the tool has looked at.
_Avoid_: Cursor, Bookmark, Offset, Position

**Download**:
One release handed to SABnzbd, and what became of it. Fetching a different
release for the same video afterwards is a second download.
_Avoid_: Job, Task, Fetch, Grab

**Release Ranking**:
The order over the releases of one video that says which of them is fetched
next. It is total and deterministic, so after a failure it names a next release
rather than only a winner.
_Avoid_: Candidate list, Shortlist, Score, Priority

**Preferred Download Quality**:
The highest named Quality a person allows the direct Download action on a
Catalogue card to choose. It is tried first, followed by each lower named
Quality. It is a Release-name hint before downloading, never the measured
Quality of the arriving file and never an Automation condition.
_Avoid_: Quality Profile, Target Resolution, Automatic Quality

**Best Available Quality**:
The highest Quality named by the Releases of a Video that could be downloaded
now, whatever the Preferred Download Quality allows. A card shortens it to SD,
HD or UHD. It is a Release-name hint like that one, and absent when no usable
Release names a Quality.
_Avoid_: Download Quality, Expected Quality, Source Quality

**Consumed**:
Said of a release that was fetched for a video, whatever became of it. The
ranking never offers it for that video again.
_Avoid_: Failed, Tried, Blacklisted

**Retry Budget**:
How many downloads one video may be given before the tool stops fetching for
it. Spent by every download, whatever became of that download, and cleared only
by the user.
_Avoid_: Attempts, Quota, Limit

**Automation Rule**:
A standing instruction that permits releases to be downloaded without being
asked. A rule only ever permits: it never forbids what another rule allows, so
rules have no order and cannot conflict.
_Avoid_: Filter, Profile, Trigger

**Origin**:
What permitted a download to be sent: a person, or every automation rule that
permitted it, each named as it read at that moment. Kept on the download for as
long as the download is kept, which is forever, so deleted rules still answer
for what they fetched. Never the cause, which says why a download failed.
_Avoid_: Cause, Source, Trigger, Reason

### Identification

**Identification**:
Deciding which video a release or a file belongs to. Always prdb's answer or a
binding prdb published, never one this tool worked out for itself — before a
download from the name, after one from the hash. Where prdb's own ladder names
no video, Preview-Hash Evidence may.
_Avoid_: Matching, Lookup, Recognition

**Identification Freshness Proof**:
An optional opaque prdb handle bound to the account and complete Identification
input tuple, used to validate a retained answer against current matching evidence
and algorithm. Its original expiry is never extended by validation. A proof does
not strengthen Confidence or establish freshness of Catalogue details.
_Avoid_: Local match, Guaranteed match, Detail freshness

**Preview-Hash Evidence**:
A User Preview prdb has linked to a video and is currently showing, whose
osHash is a video file's. A statement prdb published and a moderator approved
rather than anything this tool inferred, and the only source of an
Identification other than prdb's own answer. It never overrides that answer, it
records a Strong Confidence and its own rung, and it is never a Confirmed
Assignment.
_Avoid_: Hash match, Fingerprint, Community identification

**Confidence**:
How strongly an identification is carried by the evidence behind it. A set of
named outcomes, not an order: `Ambiguous` sits above `Exact` in the API's
numbering while meaning the opposite, so confidences are matched against a
listed set and never compared.
_Avoid_: Score, Certainty, Probability

**Candidate**:
One of several videos that fit equally well, so that none of them can be
chosen.
_Avoid_: Suggestion, Guess, Possible match

**Proposed Video**:
The one video prdb names for a file at a confidence the gate does not act on.
A question with an answer already in it: a person confirms it or names another.
Never one of several, which are Candidates.
_Avoid_: Suggestion, Guess, Probable match

**Site-Only Match**:
An identification that reached the site a release or a file belongs to and no
further. Its own outcome rather than a weak identification: there is no video,
so there is nothing to file.
_Avoid_: Partial match, Weak match

**Screening**:
The local pass that decides which cached releases are worth asking prdb about,
by comparing their names against the pre-names and titles the catalogue holds.
It runs in both directions — over releases nothing has looked at yet, and
backwards over the cache whenever a new pre-name or title arrives to reach the
rows written before it existed. A video arriving at a site is a new fact as
well, for the releases that are a Site-Only Match there. It never identifies anything: a hit is a reason,
not an answer.
_Avoid_: Matching, Pre-match, Filtering, Triage

**Identification State**:
What has been done to a cached release and what came of it. The tool's own
position over the indexer cache rather than a claim about what prdb holds — a
release nothing has remarked on is not a release prdb does not know.
_Avoid_: Match status, Verdict, Result

**Review Queue**:
Every video file the tool declined to move, waiting for the user to decide. Each
entry carries one reason for not having been moved, and that reason is what
decides which actions the entry offers. Only entries a person can decide are
counted; a file nothing can be assigned to is kept in it without waiting for
anybody.
_Avoid_: Inbox, Backlog, Unmatched

**Dismiss**:
Closing a review queue entry and leaving its file exactly where it lies. The
decision that unblocks the cleanup of a download directory without anything
being deleted.
_Avoid_: Ignore, Skip, Archive

### On disk

**Download Directory**:
Where SABnzbd leaves what it finished, and where nothing is expected to be
tidy.
_Avoid_: Incoming, Staging, Source directory

**Path Mapping**:
What turns a path as SABnzbd reports it into a path this tool can open. Needed
because the two see different filesystems whenever SABnzbd runs in its own
container.
_Avoid_: Folder mapping, Path translation, Remote path

**Collecting**:
Finding the video files a finished download left behind, by resolving the path
SABnzbd reports and looking at what is actually there, and reading each of them
once. The end of a download and the beginning of filing.
_Avoid_: Pickup, Harvest, Import

**Arriving File**:
One video file a download left behind, from the moment it is collected until it
is filed or a person has decided what becomes of it. The same thing a review
queue entry is, seen before it has a reason: a file that stops acquires a
reason, rather than becoming a second kind of thing.
_Avoid_: Pending file, Candidate file, Incoming file, Staged file

**Leftover**:
A file in a download directory that carries no video — the `.nfo`, `.par2`,
`.sfv` and cover images an unpacker leaves behind. Never moved into the
library.
_Avoid_: Junk, Sidecar, Residue, Extra

**Scan Directory**:
A mounted directory outside the download directory whose files are candidates
for the library — typically a collection that existed before this tool did.
_Avoid_: Watch folder, Import directory, External library

**Library**:
The sorted collection this tool writes, and the only directory it owns.
_Avoid_: Collection, Target directory, Archive

**Library Entry**:
One video as the library holds it, together with the files that carry it. A
second quality of the same video is another file of one entry, never a second
entry.
_Avoid_: Item, Record, Copy

**Entry Directory**:
The one directory a library entry occupies, holding its video files, its
sidecar and its entry image. Named for the entry rather than for what prdb
catalogues, because the glossary reserves _scene_ against **Video**.
_Avoid_: Scene directory, Movie folder, Item directory

**Filing**:
Moving an identified video file out of a download directory into the library,
under the name and path the layout dictates, and writing the sidecar and the
entry image that belong beside it.
_Avoid_: Import, Sorting, Organising, Ingest

**Filed Path**:
Where a video file was put when it was filed. Computed from what prdb said at
that moment and then recorded, so it is read from the record and never worked
out again — a correction prdb publishes later changes what the library displays
and not what anything is called on disk.
_Avoid_: Target path, Destination, Location

**Sidecar**:
The `movie.nfo` this tool writes into an entry directory, and where the media
server reads the video's title, date and cast from. It wins over the file name
wherever the two disagree, which is what makes the name on disk cosmetic. Never
the `.nfo` an unpacker left in a download directory, which is a leftover.
_Avoid_: Metadata file, NFO, Manifest

**Entry Image**:
The one image this tool writes into an entry directory, so the media server has
a picture for the entry. Named for the entry rather than for a slot: it is
written as `fanart.jpg` because prdb's images have the shape of the video, and
the slot whose name suggests itself is measured to look worse than none.
Distinct from the artwork the browse surfaces show, which is served from the
cache and never read back off the library.
_Avoid_: Poster, Fanart, Backdrop, Thumbnail, Cover

**Timeline Preview**:
The strip of pictures a player shows while somebody scrubs a video. **The media
server's, and deliberately not this tool's**: Jellyfin makes one out of the
Video File itself, better than anything that could be placed beside the file and
instead of it where a directory is already there. Nothing of the kind is written
into the library, and the term names a thing this tool does not own — which is
why it is in the glossary. Distinct from the Entry Image, which is one picture
for the whole entry, and from the User Preview, which is prdb's row and is shown
on this tool's own surfaces.
_Avoid_: Trickplay, BIF, Scrub strip, Chapter images

**Replacing**:
Putting an arriving video file in the place of the one the library holds at that
quality, and deleting the file it displaces. The only thing the tool does that
writes against filed content, and never something it does by itself — renaming
a filed file to carry its quality label writes against a name rather than
against content, and is not this.
_Avoid_: Overwrite, Upgrade, Swap

**Video File**:
A file on disk that carries a video.
_Avoid_: Media file, Asset

**Probe**:
The single reading of a video file, done once when a download is collected and
never repeated. It measures the file and describes it; nothing it produces
decides anything by itself.
_Avoid_: Scan, Analysis, Inspection, Media info

**Quality**:
The resolution class a video file was encoded at, read from the file itself
rather than from prdb. Named by a label — `1080p`, `2160p` — taken from a fixed
ladder, and compared only as that label, never as the pixel dimensions behind
it.
_Avoid_: Resolution, Format, Encode

**Runtime**:
How long a video file plays, read from the file because that is where this
file's own answer is. A property of the file rather than of the video: two
files of one entry may disagree, neither is corrected against the other, and
neither is corrected against the consensus runtime prdb publishes for the video.
_Avoid_: Duration, Length, Playtime

**Duplicate**:
An arriving video file whose video the library already holds under the same
quality label. Never a release: before a download there is no file, and so no
quality to compare.
_Avoid_: Copy, Repeat

**Operation Log**:
The record of what the tool did to content: one entry per video file moved,
relabelled, replaced or deleted, and one per download directory swept of its
leftovers. Every entry names who acted and why. Nothing in the tool reads it —
it exists so a person can be told, and so a later release has something to undo
from.
_Avoid_: Audit log, History, Activity, Journal

### Keeping up to date

**Sync**:
The continuous catching-up with what prdb, the indexers and SABnzbd currently
say.
_Avoid_: Refresh, Poll, Update, Crawl

**Catalogue**:
The copy of prdb's videos, sites and actors the tool holds locally. A cache of
all Actors and Sites, and of Videos in the Recent Window plus those otherwise
looked at or pinned, rather than a complete Video copy; never the library, which
is what the tool writes to disk. Video descriptions and StashDB scene IDs are
prdb-supplied metadata and external identity, not a second Identification
source. Site URL/links and optional Platform/Account context are retained;
Platform is the hosting service, distinct from the studio Network. No account
owner is inferred from a Video's Actor credits.
_Avoid_: Mirror, Corpus, Metadata store, Cache

**Catalogue Fill**:
The person-requested addition of up to the latest 500 Videos belonging to one
Site or credited to one Actor, ordered by Release Date and prepared with their
current Catalogue details. Each Site Catalogue Fill or Actor Catalogue Fill
pins its own bounded result. A later request for the same Site or Actor
replaces that result.
_Avoid_: Actor sync, Filmography import, Full backfill

**Recent Window**:
The fixed rolling ninety-day Catalogue interval Sync keeps prepared from prdb,
including current details, without the user opening a page. Indexer coverage is
separate: prove fourteen days first, target thirty, and extend optionally up to
ninety only from remaining Indexer and downstream Identification capacity.
Cached older Releases remain; their existence is not a current coverage proof.
Identification validates retained answers in the thirty-day working set and
wanted older matches, using prdb proofs where usable and conservative Identify
fallback otherwise. Other retained older answers are best effort until explicitly
reconsidered.
_Avoid_: Backfill window, Lookback, Retention period

**Artwork Cache**:
The image files the tool holds locally so that a grid does not fetch on every
scroll: one per video for the grids, and the rest of a video's pictures once a
Preview has asked for them. Disposable in both directions: it is never backed
up, and what nothing points at is evicted to hold a ceiling. The source for
every grid, and the source filing copies an entry image from — never read back
off the library.
_Avoid_: Thumbnail store, Image cache, Media cache

**Preview**:
One Video seen without leaving the grid it was found in: the card's facts, its
Actors, the actions the card offers, and every picture prdb publishes for it
rather than the one the grid shows. A sheet over a list that stays where it was,
addressed on that list's own address and closed by a click outside it. Not the
Release view, which is what the Indexers have, and not the Library Entry, which
is what is held on disk.
_Avoid_: Lightbox, Quick look, Detail page, Modal

**Pinned**:
Said of a row the tool must keep because something local points at it — a
catalogue video behind a library entry, a wanted video, a download or a review
queue entry, or a cached release that was downloaded, consumed, or identified as
a video still wanted, or the current result of a Catalogue Fill. What is
not pinned may be dropped to keep the catalogue and the indexer cache bounded.
_Avoid_: Locked, Retained, Held, Kept

**Repair**:
The bounded baseline and recovery part of Sync: re-reading Videos in the
Recent Window and pinned older Videos when coverage by the Video change feed
has not been established or is no longer current. The change feed carries
ordinary corrections and removed artwork; Repair proves local coverage rather
than mirroring the global corpus.
_Avoid_: Reconcile, Backfill, Re-sync, Refresh

**Routine**:
One named piece of work the tool runs on a schedule of its own, and its own
record of when it last succeeded. Either paced by a clock, or made due by a work
set that is not empty — in which case its interval says how often to look rather
than how often to act. A restart continues it: from its work set, which is the
ordinary case, or from a position, which only the one-shot routines carry.
Recurring or one-shot; a one-shot routine retires when it is done.
_Avoid_: Job, Task, Cron, Timer

**Work Set**:
What a routine has left to do, expressed as a query over a state rather than as
a list or a position. Not empty is what makes the routine due; empty is the
healthy idle state and never a Gap. A restart resumes by asking again, so
nothing about it can be lost.
_Avoid_: Queue, Backlog, Pending list, Inbox

**Lane**:
One of the queues the routines are divided between, each running one routine at
a time. What keeps an obligation measured in seconds from waiting behind work
measured in hours.
_Avoid_: Worker, Thread, Pool, Channel

**Wanted Sweep**:
The routine that searches the indexers for wanted videos directly, by their
title (joined by the site where the title alone is too thin), rather than waiting for them to appear among an indexer's newest
releases. The only way an older video is ever found, since no indexer will order
its results by when it was indexed. What it finds is identified like any other
release: having been searched for is a reason to ask about a name, never an
answer about it.
_Avoid_: Backfill, Deep search, Rescan

**Manual Search**:
A person's durable request to search one or all enabled indexers for one named
Video. Its results are provenance, never Identification evidence, and the
ordinary schedule executes it within the Daily Query Budget.
_Avoid_: Live search, Refresh, Ad-hoc search, Manual sweep

**Governor**:
What decides whether a prdb request is sent now or deferred, from the rate
limit read off the last response rather than from a number known in advance.
Every request passes it, including one a person asked for.
_Avoid_: Throttle, Limiter, Budget

### Getting set up

**Onboarding**:
The guided path from a fresh installation to a working one, with two entry
points: setting up fresh, or restoring a backup.
_Avoid_: Setup wizard, First run, Installer

**Connection**:
A configured route to one of the three outside services — prdb, SABnzbd, or one
indexer — together with the credential it is reached by and the verdict of the
last check against it. What a Gap names when one is missing or no longer
verifies.
_Avoid_: Integration, Endpoint, Service

**Ignored Site**:
An account restriction owned by prdb, set and lifted here or there. It prevents
new Favourite and Wanted intent and automatic acquisition, and its Videos are
offered only on the Site's own page unless the installation holds or downloads
them already. Ignoring removes earlier intent;
unignoring removes only the restriction, never recreating it. Local files and
manual Downloads survive. The projection and its cursor belong to the account
and are refetched on Restore rather than exported.
_Avoid_: Blocked Site, Blacklist

**Password**:
The single secret the user signs in with, set during onboarding and belonging
to the installation rather than to an account. The only secret this tool asks a
person to remember.
_Avoid_: Credentials, Passphrase, PIN

### Knowing it works

**Dashboard**:
A local overview of ongoing Downloads, Download attempts over the last seven
UTC dates, recent Library entries, Wanted Videos held and files waiting for a
decision in the Review Queue. It links to the places where those decisions
are made.
_Avoid_: Status, Health

**Status**:
The surface that answers whether anything is broken, cut into the six stages of
the loop. Never the dashboard, which answers what is happening.
_Avoid_: Health, Sync status, Diagnostics, System page

**Gap**:
A part of the loop that is missing or no longer usable — a connection never
configured, one that stopped verifying, or a routine that has failed enough
times to count. Named and carried where the user can see it, never silently
worked around.
_Avoid_: Warning, Error, Issue, Todo

**Brake**:
A place where the tool, working exactly as configured, is deliberately not
acting — carrying a count, the reason, and a route to the setting behind it.
Never a Gap: nothing is broken, and what it holds back may be exactly what was
asked for.
_Avoid_: Warning, Limit, Block, Throttle

### Keeping it safe

**Backup**:
The single file the tool exports, holding everything about this installation
that cannot be fetched again, and nothing that can be. Readable throughout,
credentials included, so it is as sensitive as the data volume and whatever
carries it is what encrypts it (ADR 0057).
_Avoid_: Archive, Snapshot, Dump, Export

**Restore**:
Turning a backup back into a working installation, on an installation that
holds nothing yet.
_Avoid_: Import, Recovery, Migration


### Preparing automatic acquisition

**Collection Preparation**:
The durable inventory, Identification, preview and approved import of the
existing collection. Automatic acquisition waits until required work and
explicit decisions are complete. Empty verified storage completes without an
empty approval; an unreadable directory never does.

**Wanted Autopilot**:
The supplied permission for recent Wanted Videos: a frozen initial selection
of at most 100 missing Videos, then new recent Wanted intent. Its 90-date
Release Date interval is independent of Catalogue and Indexer coverage.
Disabling it does not disable a separate custom Automation Rule.

**Collection Return**:
An explicitly approved move of one imported Video File back to its recorded
original path. Its durable plan carries full-file recovery evidence and remains
separate from the immutable Operation Log. Completion removes that file from the
Library and records a Returned act. Automatic acquisition waits until explicitly
resumed after all approved returns finish.
