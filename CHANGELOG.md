# Changelog

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and the project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

Entries describe what changed for someone *using* the tool. A refactor that
moves a thousand lines but changes no behaviour is not worth an entry; a renamed
setting or a different default is, however small the diff.

The version names the user-facing contract — the settings, the API the browser
is built against, the export format, the layout written into a library — and not
the database schema, which is migrated forward at startup and which nobody acts
on. Until the first release the version is `0.x`, and a minor bump may break
things; see SemVer's clause on initial development.

**Migrations only go forward.** Once a newer version has started against a data
directory, an older image finds a database it does not understand. Copy `/data`
before changing the tag — the backup file is deliberately not the whole of it.

## [Unreleased]

## [0.34.0] - 2027-01-02

### Added

- A video's picture now shows the best quality you can download: **SD** for
  480p, **HD** for 720p or 1080p and **UHD** for 2160p. You see it in What's
  new, Search, Wanted and on Site and Actor pages, next to the quality you
  already hold. It is read from the release names and shows the highest one on
  offer, even above your preferred download quality. Videos whose releases name
  no quality have no label.

### Fixed

- The button on a card now keeps up while the page stays open. **Download**
  appears once a release has been matched and goes away when the last one has
  been used up. Until now this needed a reload.

## [0.33.0] - 2027-01-01

### Added

- **Fans only** in Search and What's new shows OnlyFans and Fansly together
  or either platform on its own. Combine it with a title, video status,
  Favourites and your preferred order.
- Select the Site or an Actor under a video to open their latest releases.
  The other credits expand in place. Returning restores the list and its
  filters. You can also order a profile by when prdb added the videos.
- **Active Sites** and **Active Actors** in What's new show who added or
  released the most videos today, over seven days or over thirty days. Choose
  **Trending** for the largest increases over the preceding period. Each row
  opens the videos behind its count. **Show all videos** opens the full local
  selection for that Site or Actor.
- A Site now offers the same **Load latest 500 Videos** action as an Actor.
  It asks prdb for the latest releases in the background and keeps the current
  selection locally. Opening a profile alone never starts this work.

## [0.32.0] - 2027-01-01

### Added

- A card whose Video has no picture at prdb now shows a still that a prdb
  user submitted, if there is one. New stills are found automatically, as are
  those of the last seven days if you have used Previews or filed a Video
  before. For any other, open the Video's Preview once.

### Fixed

- A Release that reached an Indexer before prdb had its Video is now matched
  soon after the Video appears. Until now this could take a day, unless the
  Video was already on your Wanted list.

## [0.31.1] - 2026-12-31

### Changed

- The logo and browser tab icon now use the same lime and slate colours as
  the navigation.

## [0.31.0] - 2026-12-31

### Changed

- A slim navigation rail leaves more room for Videos. Open **More** for
  Sites, Actors, Operation log and Status. On phones, **More** also holds
  the destinations that do not fit on the bottom bar.
- Video cards group the picture, title and actions together. Only a direct
  Download has a lime button. Status filters stay in reach as you scroll,
  and the three card sizes still remember your choice.
- Search can now show only Videos from favourite Sites or Actors.
- The navigation shows outstanding Downloads next to the Review queue count.
  Cards, Dashboard and Downloads show the same progress when SABnzbd has
  reported a recent percentage. The Download history now includes artwork.

## [0.30.0] - 2026-12-30

### Changed

- Videos whose title is a single word, or a word and a number, can now be
  searched for. Manual Search and the Wanted Sweep add the Site name to
  such a title; every other title is still searched for on its own.
- A Download you started by hand is retried after a failure only while the
  Video is still on your Wanted list. Retries run as their own routine,
  **Download retries**, on the Status page.
- Such a retry now keeps to the highest Quality set under **Settings →
  Downloads**. If only higher Qualities are left, nothing more is downloaded;
  you can still choose one yourself from the Video's Releases.
- Pausing a Library preview request no longer holds up the previews of newly
  filed files. The previews it holds do not count towards the limit of 50.

### Fixed

**Finding Releases**

- Switching an Indexer off stops all of its searches. Switching one on that
  was off when fab started begins searching without a restart.
- New Releases are no longer skipped when an Indexer fails or runs out of
  budget partway through a check. The missed range is caught up.
- A maintenance or login page is no longer counted as a search without
  results. Answers that start with a byte order mark are read, oversized ones
  are refused before they fill the memory, and an Indexer that goes silent
  partway through an answer is given up on.
- An Indexer with a comma in a subcategory name is now searched. If you already
  added one, save its settings again.
- Searches that wait only for reserved Indexer queries are tried again after
  15 minutes instead of at midnight UTC.
- A one-word title with an apostrophe is searched together with its Site.

**Downloads**

- One Release whose NZB cannot be fetched no longer holds up the automatic
  Downloads and retries of every other Video, and no longer slows down the
  following of running Downloads.
- An Indexer's download limit or key error no longer uses up Releases and the
  Retry Budget.
- Stopping a Download that is still waiting to be submitted keeps it from being
  sent to SABnzbd. One that cannot be submitted yet no longer blocks the ones
  behind it.
- A failed Download is no longer fetched again, or put back on the Wanted list,
  after you removed the Video from Wanted or ignored its Site.
- A Download started by hand is retried even if an automatic one for the same
  Video failed before it.

**Library and Review queue**

- A Video you choose or confirm for a file is no longer taken back by
  preview-hash evidence or by a changed confidence setting.
- Confirming a file while a collection is still being scanned no longer cuts
  the scan short.
- Replace files the new copy normally when the old one has left the Library in
  the meantime. Deleting or dismissing an entry waits while its replacement is
  being filed.
- **File it as the only copy** keeps the Library record when the missing folder
  has come back.
- A file is no longer called identical to one that is gone from disk.
- Closing the browser during a deletion no longer leaves a record of a file that
  is gone.
- Returning a collection no longer moves a Download that replaced the original.
  A Library entry deleted before a Restore no longer blocks the collection
  import.
- Newer files are checked against preview-hash evidence even when hundreds of
  older ones have no match.

**Catalogue and previews**

- Marking a Video as Wanted again after prdb refused it once is sent to prdb.
- An older Video you add to Wanted or download is read again if prdb changed it
  while nothing here needed it.
- The Catalogue stays within its size limit when its oldest Videos are all in
  use. **What's new** keeps up after large imports at prdb.
- Pictures and user previews appear while a Preview is open instead of on the
  next visit. Files that cannot be fetched are no longer asked for endlessly.
- Generated previews still waiting when a Library preview request finishes are
  uploaded. Cancelling or pausing a request takes effect even while a preview is
  being made or sent, and **Send it again** always sends.
- An upload that never reached prdb is tried again instead of asking you to
  decide about it.
- An image server that drops the connection or goes silent no longer fails the
  whole artwork run or leaves a page waiting.

**Backup and access**

- After a Restore, Indexers are searched and prdb is read at once instead of
  after a restart or a full interval.
- Backups larger than 30 MB can be restored, up to 256 MB. Exporting no longer
  blocks other work, and a damaged file is refused with an explanation.
- A Restore can no longer overwrite a password that was set while it was being
  read.
- A session in regular use no longer ends after 30 days.

**Interface**

- A failed background refresh no longer clears what you are typing in a settings
  form. Fields are locked while they are being checked or saved.
- Failed or refused actions now say so instead of closing the dialog silently or
  hiding the message behind it.
- Holding or repeating Enter in the Review queue's Video search no longer files
  the same file twice.
- Searching no longer loses the space between two words. Alt+Left goes back
  when a Preview picture has focus.
- Automation Rules show their current state and the sizes as you entered them.
- Status no longer reports a routine as failing when it has nothing to do or its
  Indexer is switched off.
- One failed database write in a background task can no longer stop everything
  else in the same lane.

## [0.29.0] - 2026-12-26

Browse continuously and see which Videos are already in your Library, which
are on their way and which need your attention.

### Added

- Quick filters for **In Library**, **In progress** and **Not held**.
  Site and Actor counts follow the filter you carry into their Videos.
  A floating **Filters** button takes you back to the controls on long grids.
- Download badges show the percentage when SABnzbd reports one. Follow a
  problem on a card to the failed Download or the exact Review queue file.

### Changed

- Scroll through **What's new**, **Search**, **Wanted**, **Sites**, **Actors**
  and **Library** to load more cards. This also works inside a Site or Actor
  and in the Review queue's Video search. Existing page links still work.
- **What's new** now opens with all offered Videos, including those downloading
  or already in your Library. Choose **Ready to download** to narrow the list.
- Cards and the Preview show the current Download state and the Qualities in
  your Library together. A Download you start stays visible in a filtered
  grid until you leave it or change the filters.

### Fixed

- Clicking **Download** on a stale card now checks whether the Video is
  already held or on its way before starting another Download. You can still
  choose a specific alternative on the Releases page.

## [0.28.0] - 2026-12-26

You can now follow work from the Dashboard and return to the exact list you
were browsing after checking a Video, a Download or a Library entry.
**What's new** remains the start page.

### Added

- Open **Dashboard** from the sidebar or **More** on a phone. It shows
  outstanding Downloads, recent Library arrivals, files awaiting a decision,
  how many Wanted Videos you hold and a seven-day chart of Download attempts.
  The chart counts the local history by UTC creation date. Resetting a Video's
  Download history removes its attempts from the chart too.
- Choose **Compact**, **Standard** or **Large** in a grid. Standard is the
  default. The browser remembers the choice across lists and visits.
- Step between Videos on the current page with the Preview arrows or the
  keyboard. Expand a long description in place. The picture gallery keeps its
  own arrow controls.
- Starting a Download shows its title, whether SABnzbd accepted it and a
  **View Download** link. If submission could not be confirmed, the notice
  stays until you open the Download or dismiss it.

### Changed

- **What's new** distinguishes Videos ready to download from arrivals across
  the Catalogue. **View all** opens the full list. **Library** filters can
  be removed individually or together. The count of unconfirmed files opens
  the affected entries.
- **Downloads** gives titles more room on a phone and keeps the Site, time
  and current state together. **Releases** puts size, Indexer, Identification
  confidence and any Quality hint from the name within easy reach. Expand
  the history, a completed search or a Release for details. Failed searches
  keep their retry actions visible.
- **Review queue** puts file and prdb runtimes side by side. Select the five
  frames to enlarge them and scroll across the strip. Bulk actions appear
  once you select a file. Only proposed matches can be confirmed together.
- **Status** lists open Gaps and their repair links above the stages. Brakes
  stay separate. **Settings** shows all sections with current values and
  direct links. Recent Wanted autopilot and enabled custom rules each show
  their own state.
- Headings, filters, controls and status labels use consistent spacing across
  desktop and mobile layouts.

### Fixed

- On phones, the Save button stays above the navigation bar and the device
  inset. Action menus adjust to the available space at the edges of the screen.
- Return links name the destination and preserve filters, search, page and
  scroll position. Browser Back also restores your place in the list.
- Concurrent requests can share the same cached Preview on Windows while
  another reader still has the file open.

## [0.27.0] - 2026-12-24

Sites you do not want to see can now be ignored from here, and their Videos stay
out of the way.

### Added

- Ignore a Site, from the menu of one of its Videos or on its own page, and take
  it back the same way. prdb-fab asks first, because prdb also removes the Site
  from your Favourites and its Videos from your Wanted list, and unignoring does
  not bring them back. The list belongs to your prdb account, so it is the same
  one you see there.
- **Ignored** under Sites shows every Site you ignore.

### Changed

- Videos of an ignored Site no longer appear in What's new, in Search or on the
  page of an Actor. They stay on the Site's own page, and so does everything that
  is in your Library or being downloaded. This also applies to Sites you already
  ignore in prdb.
- prdb-fab no longer prepares pictures for the Videos of an ignored Site, and no
  longer asks prdb about its Releases every day, which leaves more of your
  request budget for the rest. To download one of its Videos anyway, search the
  Indexers from its Releases first.

### Fixed

- After a Site is no longer ignored, its Videos stop saying that they could not
  be marked as Wanted because of it.
- When prdb does not answer or refuses the API key, marking something as Wanted,
  as a Favourite or as ignored says so, instead of saying that prdb is
  rate-limited.
- The number beside Review queue follows files that arrive while you are on
  another page.

## [0.26.3] - 2026-12-24

This patch release empties more of the Review queue by itself, now that prdb is
surer about many files.

### Changed

- prdb is asked again about files that wait to be confirmed, not only about those
  without a match. prdb now treats a file as a safe match when the Site and the
  release date are right and part of the title or a credited Actor fits, so many
  of them are filed without a confirmation. Files that are already waiting are
  asked about after the update. If you only accept Exact identifications for
  filing, they keep waiting.

## [0.26.2] - 2026-12-24

This patch release fixes identifying releases right after a start.

### Fixed

- Identifying releases no longer fails several times in a row right after a
  start. Before, it recovered by itself only once something else had asked prdb.

## [0.26.1] - 2026-12-24

This patch release fixes signing out.

### Fixed

- Signing out leads to the sign-in page. Before, the page stayed as it was or went
  blank until it was reloaded, although the session had already ended.
- A long download directory no longer makes the Library settings wider than the
  screen of a phone.

## [0.26.0] - 2026-12-24

The Review queue is now built around its most common task: prdb already names
the right Video, and somebody only has to say yes.

### Added

- Confirm the Videos prdb proposes for a whole page of files at once, or for one
  file directly in the list.
- Every file in the Review queue shows its frames beside the Video prdb proposes,
  so most of them can be decided without opening anything.
- A file that would become a duplicate says so before it is confirmed.
- prdb is asked again about files it had no match for, first after a day and later
  once a week. As soon as it knows the Video, the file is filed or waits to be
  confirmed. Files that are already waiting are asked about after the update.

### Changed

- The Review queue is sorted by what you can do: **To confirm**, **Several
  matches** and **Library conflicts**. This replaces the filter by reason, and
  what only has to be confirmed comes first.
- Files prdb has no match for, and files whose quality could not be read, no
  longer count as waiting: not in the navigation, on Status or in notifications.
  They are kept under **No match**.
- After deciding an opened file, the next one opens.

### Fixed

- The link from Status to the files of one Download shows only those files.

## [0.25.1] - 2026-12-24

This patch release updates the libraries prdb-fab is built on. Nothing about how
it is used changes.

### Changed

- Updated the server and interface libraries, including the prdb client, the
  database layer and the router behind the pages.

## [0.25.0] - 2026-12-24

The lists of Videos, Sites and Actors have been redrawn. Cards are calmer, look
and behave the same everywhere, and use the whole width of the window.

### Added

- Cards show the Runtime on the picture, with what is already in the Library or
  downloading.
- Sites and Actors can be marked as a Favourite directly on their picture.
- Search, filter and sort the Wanted list.
- Go straight to a page in any long list.
- What's new says how many Videos arrived since you last saw all of them, also
  while only the ones ready to download are shown.

### Changed

- Videos on a Site's or an Actor's page have the same actions as everywhere
  else, including **Download**.
- **Download** is the only highlighted button on a card. Wanted is now a bookmark
  on the picture, and the heart is only used for Favourites.
- Library cards show just the Video and a menu; **Find another Release** moved
  into that menu. The file check above them is folded into one line.
- Search shows all Videos by default again. Choose **Ready to download** to
  narrow it.
- Lists use up to six columns on wide screens and two on phones. The release
  date is no longer cut off by a long Site name.
- Lists keep showing their previous content while another page, search or filter
  loads.

### Fixed

- **Ready to download** no longer lists Videos that turn out not to be
  downloadable, and leaves out those already downloaded.
- The Downloads list refreshes by itself, and keeps what it shows if one refresh
  fails.
- **Stop following** says why when there is nothing left to stop.
- A Wanted mark that prdb has not received yet is shown as waiting to be retried
  instead of as blocked.
- The arrow keys move the slider in a Preview instead of jumping to the next
  Video.

### Security

- Updated dependencies with known vulnerabilities, in the server and in the
  interface.

## [0.24.0] - 2026-10-27

Library maintenance, safer collection imports and returns, and a more compact
interface make large collections easier to operate. This release also improves
catalogue synchronisation and makes connection and automation setup clearer.

### Added

- Guided Wanted automation setup and collection preparation with explicit approval.
- Manual catalogue synchronisation controls and clearer progress and freshness information.
- SFW mode to blur images across browsing surfaces.
- Recheck unconfirmed files or the entire Library, with background progress and
  no automatic replacement Downloads.
- Collection import previews show remaining copy space and available capacity.
  Copies wait and retry when the destination lacks space.
- Optional grouped JSON webhook notifications for Gaps and Review Queue work,
  with recovery messages and persistent duplicate suppression.
- Preview and approve returning imported files to their original paths, with
  conflict checks, restart recovery and an explicit acquisition resume step.
  Restore requires renewed confirmation of unfinished return paths.
- Backup format 7 carries notification settings and collection return plans;
  formats 1–6 remain readable.


### Changed

- More compact, responsive browsing for search, Sites, Actors, Wanted and Library;
  search shows download-ready results by default.
- Reworked settings and connection forms with clearer help and check results.
- Faster initial catalogue synchronisation, quota-aware scheduling and lower
  database costs for catalogue, Status and Release ranking.
- Overlapping Status polls share a local snapshot for up to five seconds.
- prdb-fab has a logo. It replaces the "pf" mark in the header, on the sign-in
  page and while the app loads, and the browser tab shows it as the favicon.

### Fixed

- prdb answers matched by its `Md5` or `SiteDateTitle` rung no longer stop
  Identification with an error. A fresh scene-group Release that prdb names
  from Site, release date and title at Probable Confidence passes the
  default BeforeDownload Gate. A rung prdb adds later is shown as
  `Unrecognised` with its Video and Confidence, and neither gate acts on it
  until the tool knows the rung.
- Completed Downloads whose SABnzbd storage path was missing are queried again
  by their job identity, so collecting resumes when SABnzbd supplies the path.
  Missing or failed history reads do not reopen or fail a completed Download.
- Indexer Cache overflow caused by the protected Recent Window and pinned
  Releases is logged as normal retention. Older unexamined Releases still raise
  a warning when they prevent eviction; no protected Release is discarded.

## [0.23.0] - 2026-10-10

Catalogue changes now arrive incrementally from prdb, including corrections to
older Videos you still hold or want. Ignored Sites, removed Videos and withdrawn
user previews are reflected locally while your Library files and history stay
under their original identity.

### Added

- Site and Video change feeds with resumable progress and a bounded baseline
  for the Recent Window and pinned Videos. Status shows baseline completion,
  feed freshness and lag; fallback repair covers missing progress and shutdowns
  longer than the guaranteed deletion history.
- Availability explanations in the Library, Review Queue, Downloads and Video
  Preview when prdb removes a Video or merges it into another. Local files,
  confirmed assignments and historical reports are retained without merging
  Library Entries or changing Filed Paths.
- Video descriptions and Site website links in the existing Preview and Site
  views. Creator Platform and Account information is shown separately from the
  studio Network where prdb supplies it. External links are validated and
  descriptions are displayed as text.

### Changed

- Site updates use an incremental feed after their baseline completes, and a
  caught-up Video feed replaces repeated detail reads for unchanged Catalogue
  data. Discovery and the Recent Window sweeps continue.
- Ignored Sites are read from your prdb account. Known ignores prevent new
  Favourite/Wanted intent and automatic acquisition; unignoring does not restore
  old intent. Manual Downloads and held Library content remain intact, and
  observing an ignore does not alter SABnzbd's queue.
- The prdb client now uses Prdb.Sdk 0.17.0 through the existing request governor.

### Fixed

- Change feeds keep the exact timestamp and UUID cursor on nonempty final pages
  and advance empty pages to prdb's settled server time, including when every
  received row is discarded locally.
- Account preference refusals distinguish an ignored Site from a Wanted Video
  limit. Rate-limited manual intent remains pending, while permanent refusals
  explain what needs to change.
- Explicit deletion events and missing media links withdraw user previews even
  when moderation labels are unchanged. Cached JPEG/VTT pairs and Identification
  evidence stop being used together; older snapshots cannot restore them.
- Schema upgrades preserve the availability of existing Catalogue Videos until
  prdb supplies an actual removal.

### Upgrading

- **Copy `/data` before updating.** Database migrations only go forward; the
  application Backup file is not a full copy of the data directory and cannot
  make an older image understand the upgraded database.
- The first sync establishes its baseline in bounded background turns. Ordinary
  browsing reads local Catalogue data throughout. The Backup format and filed
  Library layout are unchanged.

## [0.22.0] - 2026-09-14

prdb shows a second kind of picture beside its own: sprite sheets its users made,
each cut from one specific file. Both directions of that arrive here. A Preview
now shows them under the Video's own gallery, as a strip you can scrub through
with a finger or the arrow keys; and because each one carries the hash of the
file it was made from, a downloaded file prdb's own lookup could not name is now
identified from one — at no request cost and through the same gate you
configured.

The other direction is new to this tool: it now makes sheets of its own and
sends them back. A file that has been filed and identified gets a grid of tiles
and the WebVTT that times them, generated in the background and submitted one a
minute. It is the only thing this tool sends that strangers see, so nothing is
generated or sent until a page has said exactly what leaves — and the library
you already hold is published only if you ask for it.

### Added

- **The pictures other people made.** prdb publishes a second kind of picture
  beside its own: ones its users submitted, each made from one specific file.
  A Preview now shows them under the Video's own gallery, in their own section,
  because they are a picture of a *file* rather than of the Video.
- **A scrubbing strip where somebody made one.** Where a submitted preview is a
  sprite sheet with times, the Preview draws it as what it is — one tile at a
  time, with a slider that works with a finger, a mouse or the arrow keys, and
  the second each tile belongs to. Nothing plays and nothing streams: it is a
  picture and a list of times.
- They are fetched as you scroll to them, like every other picture in the
  sheet, and asked for from a small reserved share of the request budget — so
  opening a Video and moving straight on costs nothing.
- **A picture a moderator removes stops being shown.** These are moderated, and
  removal and restoration both reach this tool within the hour. A withdrawn
  preview disappears from a sheet that is already open, and a restored one
  comes back.
- **Some files prdb cannot name are now identified anyway.** A submitted
  preview carries the hash of the file it was made from, so when prdb publishes
  one under a Video it is saying, in a moderated way, that a file with that
  hash is that Video. A downloaded file prdb's own lookup could not name is now
  matched against those — and where exactly one Video is named, it is
  identified and filed like any other, at a Strong confidence and through the
  same gate you configured. It costs no request, so a file that has sat in the
  review queue for a week is picked up the moment you open its Video's Preview.
- Where the evidence disagrees with itself, or names something prdb did not
  list, nothing is chosen and the file stays in the review queue with the
  reason spelled out — and the pictures made from that exact file are shown
  beside it.
- **A withdrawal after the fact never moves a filed file.** If prdb stops
  showing the preview a file's Video was named from, nothing is renamed,
  deleted or reassigned: the file is flagged so you can look at it, and the
  flag goes away by itself if the preview comes back.
- **A third Reporting switch: publishing previews back to prdb.** prdb shows
  pictures its users made from their own files, and this installation holds
  files and can make them. The switch is on, it is independent of the other
  two, and it is the only thing this tool sends that strangers see.
- **Nothing is published before you have read what it publishes.** Setting up
  gains a last step saying what leaves and where it goes; an installation that
  was already running is told on Settings → Reporting, and until it has been,
  nothing is generated and nothing is sent. Status says so while it waits.
  Turning the switch off stops future publications — prdb has no retraction for
  one it has accepted, and neither does this.
- Only files filed from now on, and only ones prdb identified. What the library
  already holds is left alone.
- **The sheets themselves are now made.** Once a file has been filed and the
  channel has been explained, a scrubbing sheet for it is generated in the
  background — a grid of 320x180 tiles cut from the runtime already measured,
  ten seconds a tile between two dozen and four hundred of them, with the
  WebVTT that says which tile is when. One file at a time, never while
  collecting or filing, and never inside a request.
- The tool checks its own output the way it checks somebody else's: the sheet
  has to be the grid that was asked for and the cues have to read back against
  it, or the pair is discarded rather than kept.
- Nothing is decoded twice over. A file whose bytes changed since it was filed,
  one that has left the library, and one prdb already shows a sheet of are each
  passed over with the reason recorded.
- **And they are now sent.** One sheet per minute leaves for prdb, in the
  background, from a share of the request budget of its own — so a publication
  backlog never holds up identifying a file that has just arrived. What leaves
  is the picture, its list of times, the hash of the file it was made from and
  the Video it is filed under, and nothing else: not the file, not its name,
  not the path it sits at.
- prdb's answer decides what the tool says. Accepted means *submitted* and
  never *published* — the picture is in moderation, and the tool only says it
  is public once prdb shows it back. A refusal is the end of it: the picture is
  discarded and nothing tries again, because a second identical upload does not
  answer whatever a moderator objected to.
- **An upload nobody can account for is left alone.** If a request leaves and
  no answer comes back — a timeout, a dropped connection, a container that
  stopped mid-upload — the tool cannot find out whether it arrived: prdb
  publishes no way to ask about a picture still in moderation. So it says so on
  Status, keeps the picture, and does **not** send it again. Sending it twice
  would put a duplicate in a public gallery that nobody can take down, and the
  cost of waiting is a line on a page.
- Where prdb later shows a picture made from that same file, the doubt settles
  itself and the upload is recorded as having arrived. Nothing waits on it.
- Changing your prdb key drops whatever was waiting to be sent rather than
  sending one account's queue under another's. What was already sent is kept,
  so nothing is published twice.
- **A page that says where every picture stands.** Settings → Reporting →
  Published previews counts what is waiting to be made, what is queued, what
  prdb accepted and — separately — what prdb is actually showing. Submitted and
  published are different words on that page and they stay different: an
  accepted submission is in moderation until a read endpoint hands the picture
  back.
- **The library you already hold can now be published, by asking.** The page
  says how many files it would be and what publishing them sends, and nothing
  starts until you say so — not upgrading, not turning the switch on, and not
  restoring a backup. It then works through them one at a time in the
  background, and a file you download while it runs still gets its own picture
  submitted first.
- The request can be paused and resumed, and cancelled. Cancelling gives up
  what has not been sent, pictures included, and takes back nothing that has —
  prdb has no retraction. Asking again later offers only the files the first
  request did not reach, so nothing is ever published twice.
- **An upload nobody could account for is now yours to decide.** Each one is
  listed with what happened to it and two buttons: send it again, which
  publishes it if it never arrived and duplicates it if it did, or leave it,
  which discards the picture and never offers the file again. The tool still
  does neither on its own.

### Changed

- The backup file's format is now **4**. A file written by an older build still
  restores: it arrives with the new channel switched on and not yet explained,
  which is the same position an installation that upgraded is in, and with no
  record of anything published — which is the truth about it, because no build
  that wrote an older file could send one.
- The backup file now carries which previews have been submitted to prdb. It
  has to: a submitted picture cannot be looked up while it is in moderation, so
  a restore without that record would publish the whole library a second time.
  The pictures themselves are not in the file — they are made again from the
  files.

## [0.21.0] - 2026-09-13

A picture on a browse grid is now something you can open. Click one and the
Video appears over the list you were in — the facts, the actors, the same
actions the card offers, and every picture prdb publishes for it rather than the
one tile you were looking at. The list stays where it was underneath, four
gestures close it, and the arrow keys walk to the next Video without closing
anything.

### Added

- **A Preview on every Catalogue grid.** The artwork and the title of a card on
  What's New, Search, Sites, Actors and Wanted open the Video in place: a panel
  against the right-hand side on a wide window, the whole screen on a phone.
  Click outside it, press `Esc`, press the close control or press the browser's
  back button to get back to exactly where you were — the list is never
  reloaded, re-paged or scrolled away. It is an address, so a Video you have
  open can be linked to and reloaded.
- **The rest of a Video's pictures.** prdb usually publishes several images per
  Video and the grids have only ever shown one. The Preview shows them all: the
  familiar one large, the others as a strip underneath, with a click, the arrow
  keys or a swipe to move between them. They are fetched as you scroll to them
  rather than all at once, so opening a Video and moving straight on costs one
  picture.
- **Actors, the Site and the runtime on the Preview**, each a link onward, and
  the card's own Download, Mark Wanted and View Releases exactly as they behave
  on the card.
- **`←` and `→` step through the page** while a Preview is open, moving the
  list underneath with them. They stop at the ends of the page rather than
  fetching the next one. With a picture selected the same keys move through the
  pictures instead.
- **A Video with no picture asks prdb once.** Around one Video in ten arrives in
  the catalogue before its artwork does. Opening its Preview now asks for it,
  at most once a week per Video, from a small reserved share of the request
  budget — so it fills in while you look rather than whenever the background
  sync gets to it. The panel never waits for it.

### Changed

- **The artwork cache may now hold more than one picture per Video.** The extra
  ones are fetched only when a Preview asks for them, count against the same
  8 GiB ceiling as the rest of the browsing cache, and are the first thing
  dropped when it is reached. Nothing about the picture your library and your
  grids use has changed, and nothing extra is fetched in the background.
- **A held Video's extra pictures are droppable.** Previously every image row of
  a Video in your library sat outside the cache ceiling. Only the one picture
  the library and filing use does now — otherwise a gallery you opened once
  would have been kept forever.

## [0.20.0] - 2026-09-13

The installation is now something you can carry. One file holds everything the
tool cannot fetch again, a fresh container can be started from that file instead
of from nothing, and what the library says it holds is checked against what is
actually on disk.

Settings became one surface rather than a dozen screens built one at a time: a
rail that says what each group currently holds, three Indexer controls that
unattended code has always read and nobody could set, and forms that no longer
show a default as though it were an answer. Browsing is quicker because the
artwork now arrives before you do, and Downloads reads as a list rather than as
a wall of cards.

### Added

- **Backup: one portable file, from `Settings → Backup`.** It holds your
  settings, every indexer with its address and key, the SABnzbd connection and
  its path mapping, your prdb key, every automation rule including the disabled
  ones, the review queue, and the local record of what was downloaded, what was
  filed where, which releases are used up and what has already been reported to
  prdb. It does not hold anything that can be fetched again — the indexer cache,
  cached artwork, prdb's catalogue, or the video files.

  **The file is readable, credentials included, and that is deliberate.** The
  screen says so before it writes one and asks you to acknowledge it. Whatever
  you already back up with encrypts everything it carries under a key you
  manage; a second passphrase underneath that would be one more thing to lose at
  exactly the moment you need the file. Treat the file as you treat the data
  volume and put it somewhere that encrypts it.

- **Restore, as the second way to begin.** A container that holds nothing yet
  offers *Restore a backup* beside *set a password* — the login credential is
  inside the file, so there is nobody to sign in as yet. It asks once where your
  library and your downloads are mounted in this container, prefilled with
  wherever they were on the machine that wrote the file, and re-roots every
  recorded path. It refuses an installation that already holds an indexer, an
  automation rule or a library entry, and names what it found. A file from a
  newer version of the tool is refused by name rather than half-read.

  Afterwards, outstanding downloads are picked up at SABnzbd by their job id
  where it still knows them; where it does not, the download counts as failed
  and that release stays used up for the video, which is the same rule that has
  always applied.

- **Library verification, and a `Verification` filter on the Library.** A
  background pass checks that each filed file is where the library says it is,
  using the cheap hash rather than reading whole files. Until it has, entries
  count as held, so automation will not decide to fetch them again. **Nothing is
  deleted and nothing is re-fetched over a file that is missing** — a library
  mounted somewhere else looks exactly the same from here — and no report to
  prdb is retracted. What could not be confirmed is a count on Status, linking
  into the Library filtered to it.

- **An Indexer can be ranked, given a budget, disabled and deleted.** `Enabled`,
  `Rank` and `DailyQueryBudget` are read by code that runs unattended, and none
  of the three could be set from anywhere; an Indexer could not be removed at
  all. Status said as much, routing *"X's daily query budget is spent"* to a
  page on which that budget did not appear. They are an act of their own rather
  than fields on the connection check: changing a rank does not spend a query,
  and a broken Indexer can be disabled without the re-check failing and taking
  the change with it. Rank stays a list position — two buttons per row, because
  a reorder that needs a drag cannot be done from a keyboard — and a move
  renumbers the list from zero. Deleting one says what goes and what stays: the
  cache goes, the Downloads stay, and a rule left with no permitted Indexer
  comes back disabled rather than silently inert.

- **Automation's retry budget has a field.** It is the third of Automation's
  controls and had none anywhere; it takes 1 to 10.

### Changed

- **Settings is one surface.** Reaching a setting was the sidebar, then an index
  page whose whole content was links, then the mask — and once inside there was
  no way across to a sibling, while the routes for a single Indexer and a single
  automation rule appeared in no navigation at all, although Status links
  straight into them. Every settings page now has a rail beside it, in the order
  the settings are grouped, each group saying what it **currently holds** rather
  than what it is for, with the Indexers and the rules nested under their
  groups. A group that Status is pointing a Gap or a Brake at is marked, so the
  surface says where the loop is bleeding before anything is opened. Below
  52rem the rail is that page and a mask replaces it. Leaving a mask now returns
  to where the visit began rather than to the index, wherever it was entered
  from.

  The masks say more than they did. **Library** names the root it has and opens
  with it, and says what replacing it does — nothing moves and no record is
  rewritten, because a filed path is computed once and recorded. **Automation**
  reads as rules: one card each, saying in a sentence what it permits, with the
  enable switch on the card. **Identification** says how its two gates relate,
  and remarks on a pair that inverts the intent while still permitting it.
  **Reporting** puts each count beside its own switch, where an unread count
  used to show as a confident zero. **Account** reads as three parts, so the
  button that ends a session no longer sits directly under the one that changes
  the password.

- **Browsing the catalogue no longer waits for the pictures.** Clicking Search,
  Sites or What's New took seconds before the grid appeared, and none of it was
  the database: the queries behind those grids answer in tens of milliseconds
  even at fifty thousand videos. What was slow was the artwork. Only images of
  videos you hold were fetched in advance, so a grid of two dozen tiles meant
  two dozen live fetches from prdb's CDN before it was complete, each one
  written to disk and served on the way past.

  The catalogue's artwork is now fetched before you look at it, newest release
  first, along with the front of the Actors list. The cache this fills may take
  **eight gigabytes** rather than two — two held about a sixth of a catalogue
  this size, which is why most of every grid was still a live fetch. Filling an
  empty cache takes a few hours in the background and costs nothing from your
  prdb budget; nothing waits on it, and a tile that is not there yet is fetched
  the way it always was.

  Your browser may also now keep an artwork image for a year instead of a day.
  The old horizon expired between one visit and the next, so every visit
  re-fetched every tile through the tool. A video that simply has no picture is
  remembered as such for a week; a CDN that did not answer in time is still
  retried after five minutes, which it was not able to tell apart before.

  Two things underneath, for anyone watching disk activity: serving an image no
  longer writes a row every time — two dozen writes per grid, against a database
  with one writer, on disks where a write costs 40 ms — and the write-ahead log
  is now emptied daily instead of growing to tens of megabytes.

- **Downloads reads as a list.** Fifty cards that had to be read one at a time
  are one line each: the state as a symbol whose shape says as much as its
  colour, the Site in front of the title — a catalogue title on its own does not
  name a video, and they repeat across sites — the size, and when it was
  submitted.

  Everything a card carried is still there, beside the list rather than inside
  every row: the sentence about the state, the failure message, the release that
  was submitted, SABnzbd's last word on it, the indexer, the origin with its
  rule links, the job id and the stage log. A selected Download has its own
  address, `/downloads/<id>`, so it can be linked and the back button does what
  it looks like it does; where the window is too narrow for two columns that
  address is a page of its own, with a way back that keeps the filters it was
  reached with. Older `/downloads?download=<id>` links still arrive.

  The state filter is a strip that carries a count per state, so *is anything
  stuck?* is answered by looking rather than by filtering, requesting and
  reading a total. Choosing an indexer narrows those counts; choosing a state
  does not, since they are what the choice is made from. Stop following moved
  out of the rows into a bar that appears once something is selected and says
  how many it covers.

- **`Settings → Backup` is no longer a named placeholder.** It was listed and
  greyed out; it is now the page above.

### Fixed

- **A settings form no longer shows a default as though it were your answer.**
  Four screens rendered one while the read behind them was still in flight and
  then jumped when it landed, so somebody answering in that window answered a
  question the tool had not asked. Every form now starts from the value it read.
  With it, five more faults that ran through the whole surface: Save is offered
  only once something has actually changed; a group heading is announced
  together with the choices under it rather than as a stray sentence; a read
  that fails says what failed instead of `Error: Failed to fetch`; the
  Automation cap no longer puts its stored value back the moment the field is
  cleared, which made it possible to prefix but never to replace; and deleting
  an automation rule asks in the application's own confirmation dialog rather
  than the browser's. A filesystem path quoted back by the SABnzbd step also
  reads as a path again instead of as a numbered row.

- **Sorting Catalogue Search by title now ignores case.** It put every
  lower-cased title after every upper-cased one, so `Zebra` came before `apple`
  and half the alphabet was in the wrong place. Accented letters still sort
  after the unaccented ones, which the Library has always done too and which
  SQLite offers nothing better for.

## [0.19.0] - 2026-09-11

This release settles what order things come back in. The Library leads with what
arrived most recently and can be sorted by hand, the grids that quietly
disagreed with one another no longer do, and the database finally tells its
query planner what is in it. A connection form also stops saying a change was
saved when it was not.

### Changed

- **The Library now shows what arrived first, and its order can be changed.**
  It was sorted by title with no way to change it. The new default is the most
  recently filed Library Entry, and a `Sort by` control offers the filing date
  and the title in either direction. The choice is in the address bar, so a
  sorted Library can be linked to.

- **The SABnzbd settings now say what is stored.** The category is chosen from
  a list SABnzbd only answers once the address and the key have been checked,
  so until then the page showed two filled fields and nothing about the two
  answers behind them. A line under the form now names the address, the
  category, and both halves of the path mapping, and it moves when a save
  lands — which is what tells a check that passed from a check that was stored.

### Fixed

- **A green "saved" sentence no longer outlives the form it was about.** Every
  connection form kept its verdict on screen while the fields under it were
  edited, so changing a SABnzbd category, an indexer's name or the Library root
  left a sentence saying the previous submission had been stored — and the
  Library root's button went on reading `Stored` over a path that was not. The
  verdict is now dropped as soon as anything is typed or chosen, so the only
  thing on screen saying a connection was saved is one that was.

- **The database now tells its query planner what is in it.** It had never been
  analysed, so SQLite planned every join from its built-in guesses and the
  Library grid was five times slower than it needed to be. Statistics are now
  written at startup, and a monthly routine renews them — an installation that
  records its statistics while it is nearly empty and then grows into hundreds
  of thousands of rows was measured costing a Site-filtered grid seven times.
  There is nothing to configure.
- The Library grid is now ordered case-insensitively. It sorted on the raw
  title, so a lower case title sorted after every title starting with a capital
  letter rather than among them.
- Quality labels are now listed best first everywhere they are shown. They were
  sorted as text, which put `1080p` above `720p`, buried `2160p` in the middle
  and, in a Library Entry, listed the weakest file above the strongest.
- A Download list shown before a confirmation no longer reorders itself. Two
  Downloads created in the same tick had nothing to separate them, so a Video's
  Download history and the selection in a stop-following confirmation could
  come back in a different order every time they were read.
- A Library Entry now says how many operations it is showing. It embeds the 50
  most recent ones and has no pager, so an entry with a longer history lost the
  rest of it without saying so.
- A Site page now lists its Videos newest first. It was the last Video grid
  ordered alphabetically, which made the two identical grids on a Site page and
  an Actor page disagree without either of them saying so.

## [0.18.0] - 2026-09-04

This release makes every Actor a complete local profile and lets a person
prepare a bounded recent slice of that Actor's Videos on demand.

### Added

- Actor pages now show the complete profile data published by prdb, including
  aliases, biography, personal facts, career details and external links. Actor
  search also finds aliases.
- An Actor page can load up to the latest 500 credited Videos by Release Date.
  The governed background fill shows progress, resumes after a restart and
  keeps its current bounded result available in the local Catalogue.

## [0.17.0] - 2026-09-04

This release turns the Review Queue into a focused comparison workspace so a
person can verify an uncertain match from the arriving file itself.

### Added

- The Review Queue now presents one Arriving File at a time with an on-demand
  five-frame contact sheet beside the proposed prdb Video artwork and facts.
  File, directory and Release names are kept directly against the proposed
  title so uncertain identifications can be verified quickly without exposing
  the local file for playback.

### Changed

- The Library card action is now labelled "Delete Video" so its destructive
  effect is immediately clear.

## [0.16.0] - 2026-09-04

This release makes a held Library Entry actionable from its card and gives a
person a verified, auditable way to remove it.

### Added

- Library cards now offer the complete Release workspace as their primary
  action and an overflow menu for opening the Video in prdb or permanently
  deleting the complete Library Entry. Deletion names and confirms every Video
  File, verifies it has not changed, and records one Operation Log entry per
  removed file. A previously reported Fulfilment is then retracted through the
  ordinary governed Reporting routine.

## [0.15.2] - 2026-09-04

This patch release makes the Library feel like the held half of the same
Catalogue browsing experience as What's New.

### Changed

- Library now uses the same responsive artwork grid, page rhythm and card
  hierarchy as What's New while keeping its title, Site, Actor and Quality
  filters together above the held collection.

## [0.15.1] - 2026-09-04

This patch release makes Catalogue cards easier to scan and keeps an active
Download visible from the surfaces where it was started.

### Changed

- Catalogue grids use larger artwork and wider cards across What's New, Search,
  Wanted, Sites and Actors. They show one card per row on phones, preserve the
  primary action label there, and use up to four columns on larger screens.
- Catalogue pages contain 24 Videos instead of 48, keeping one-column mobile
  browsing to a manageable length.
- Cards with an active Download now show whether it is downloading or being
  processed and link directly to that Download instead of offering another
  Search.

## [0.15.0] - 2026-09-04

This release turns the Catalogue's primary Download action into a one-click
choice while keeping exact Release selection available and explicit.

### Added

- Catalogue-card Download buttons now submit directly to SABnzbd using a saved
  preferred highest Quality with lower-Quality fallback. The new Downloads
  setting controls that ceiling, while each card's overflow menu retains the
  complete Release view for inspection and exact selection.

### Changed

- New installations enable both prdb Reporting channels by default. Existing
  installations keep their saved Fulfilment and Confirmed Assignment choices.

**Before updating:** copy `/data`. Migrations only go forward, so an older image
cannot use a data directory after 0.15.0 has started against it.

## [0.14.2] - 2026-09-02

This patch release makes the Operation Log easier to scan while preserving the
complete filesystem evidence behind every recorded change.

### Changed

- Operations are grouped by day and shown as responsive, colour-coded events
  with compact file names, timestamps, actors, reasons, and origins.
- Expandable details expose act-specific paths, replaced files, and every
  removed leftover, with controls for copying paths.
- Act filters cover all five operations and adapt to narrow screens, while
  pagination reports the displayed range and stays out of the way when unused.

## [0.14.1] - 2026-09-02

This patch release makes the Review Queue quicker to scan and safer to work
through, especially when several arriving files need the same decision.

### Changed

- Queue entries explain why they need attention, surface their useful evidence
  in a responsive layout, and make long source paths easy to copy.
- Multiple entries can be selected for dismissal or source-file deletion, with
  an explicit summary and confirmation before a destructive action runs.
- Video matching uses paged, artwork-backed result cards and keeps the selected
  match visible while a filing decision is in progress.

## [0.14.0] - 2026-09-02

This release makes acquisition choices and Download history easier to scan,
especially when a Video is already in the Library.

### Changed

- Catalogue cards across What's New, Search and Wanted now use the same compact,
  context-aware actions. Site and Actor browsing use the same visual language,
  while Sites show held Video counts and can be filtered to those represented in
  the Library.
- Release pages show held qualities before search and Download actions, describe
  consumed Releases as already used, and distinguish downloading another version
  from acquiring a Video that is not yet held.
- Downloads are presented as responsive cards with prominent states, failure
  messages and essential metadata. SABnzbd job IDs and the formatted stage-log
  JSON stay collapsed until their details control is opened.

**Before updating:** copy `/data`. Migrations only go forward, so an older image
cannot use a data directory after 0.14.0 has started against it.

## [0.13.0] - 2026-08-30

This release makes the Catalogue's everyday decisions faster to reach and
clearer to scan, from finding a useful Video through starting its Download.

### Fixed

- `Open in prdb` links now use the application host at `app.prdb.net`.

### Changed

- Catalogue Search now defaults to Videos that are neither held nor being
  downloaded, newest Release first. The page exposes local acquisition-state
  filters and Release date, prdb recency, title and query-relevance sorts, all
  preserved in its URL.
- Manual Download buttons submit an eligible Release directly after the local
  plan check instead of asking for a second browser confirmation.
- Wanted cards now prioritize their Release action, expose removal as a compact
  state control, and collect less frequent external actions in an accessible
  overflow menu.

**Before updating:** copy `/data`. Migrations only go forward, so an older image
cannot use a data directory after 0.13.0 has started against it.

## [0.12.1] - 2026-08-30

### Fixed

- Background prdb work held behind a reserved share now asks again when the
  reported hourly reset elapses. It no longer reuses the same stale remaining
  count for up to a full hour while newly available request slots go unused.

## [0.12.0] - 2026-08-30

This release makes recent availability a background guarantee instead of a
side effect of opening a Release page or starting a Manual Search.

### Added

- **A rolling 90-day Recent Window.** prdb Catalogue details and every enabled
  Indexer's recent Releases are filled in the background, resumed after a
  restart and completely proved again at least daily. Late Indexer visibility
  and temporary outages are therefore repaired by a later pass.
- **Observable coverage.** Status names incomplete or stale prdb and per-Indexer
  coverage as Gaps, while Release pages distinguish a prepared result from an
  initial window that is still filling.

### Changed

- Every Release inside the Recent Window is submitted to prdb Identification
  without depending on local Screening, Wanted state, pinning, Manual Search or
  a page visit. Recent answers and Catalogue details become due for revalidation
  after about 23 hours; prdb remains the only Identification authority.
- Recent Catalogue and Release rows are protected from count-based eviction.
  Older rows retain the existing pin and bounded-cache rules, so a cache may
  exceed its nominal ceiling when the current source volume requires it.
- Updated `Prdb.Sdk` to 0.13.0. Local development can now point the composed
  application at an HTTP loopback prdb stand-in through `Prdb:BaseUrl`; the SDK
  continues to require HTTPS for every non-loopback authenticated origin.

**Before updating:** copy `/data`. Migrations only go forward, so an older image
cannot use a data directory after 0.12.0 has started against it.

## [0.11.0] - 2026-08-30

This release makes the primary manual use case explicit: choose a known Video,
ask enabled Indexers for it, inspect Identification, and submit an eligible
Release without hunting through operational controls.

### Added

- **A first-class Search destination.** Local title search leads directly from
  any Catalogue Video to its Release workspace; Video cards now name the
  Indexer-search action while Site and Actor actions truthfully name cached
  Release views.
- **Durable Manual Search.** A person can search all enabled Indexers or one
  selected Indexer for a Video. The request is stored before the response and
  the ordinary sync scheduler performs one bounded title query per Indexer
  within unreserved Daily Query Budget. Progress, deferral, failures, retries
  and Identification counts remain visible after refresh or restart.
- **Release-level manual Download choices.** Eligible Releases expose their
  existing preview-and-confirm Download action; every ineligible row now says
  why it cannot be submitted or links to the Video it was identified as.

### Changed

- A Manual Search result is provenance, not Identification evidence. New rows
  enter `Awaiting`, settled rows stay settled, and only prdb may attach a Video,
  Confidence and `matchedBy`.
- Recent Manual Search records are disposable, retained for seven days and
  excluded from Backup. They pin their Video and returned Releases only while
  retained.

**Before updating:** copy `/data`. Migrations only go forward, so an older image
cannot use a data directory after 0.11.0 has started against it.

## [0.10.0] - 2026-08-29

This release turns the local catalogue into the front of the acquisition loop:
account preferences can be changed without leaving fab, and What's New exposes
the decisions that were previously hidden behind Release tables.

### Added

- **Wanted and Favourite actions backed by prdb.** Video, Actor and Site
  preferences are written through the governed SDK connection, projected
  locally after success, and expose retryable inline failures without sending
  the account key to the browser.
- **Favourite-first visual Actor and Site directories.** Both default to the
  favourite scope, preserve scope, search and page in the URL, and order by
  local Video count. Actor profile artwork uses fab's bounded cache; Sites use
  a clearly representative Video preview while canonical Site artwork remains
  an upstream API request.
- **A decision-ready What's New.** Cards show Wanted, outstanding Download,
  held Quality and Release availability, with Wanted, one-click best Release,
  Release inspection and Site actions. A server-side checkpoint reports what
  is new since the previous loaded visit across browsers.

### Changed

- A manual Video Download now durably records Wanted intent and its SABnzbd
  reservation before either account or Download submission can be written
  remotely. Pending work resumes after restart; an uncertain submission is
  never repeated blindly, and stale feed data cannot erase pending intent.

**Before updating:** copy `/data`. Migrations only go forward, so an older image
cannot use a data directory after 0.10.0 has started against it.

## [0.9.0] - 2026-08-29

This release completes Wanted automation. Unordered permission rules can now
run the existing ranked Download path unattended while the same local safety
facts remain authoritative and inspectable.

### Added

- **Automation Rules over Wanted Videos.** Each rule allows one or more enabled
  Indexers and optional minimum and maximum Release sizes. No enabled rule is
  the off state. Enabling or changing a rule schedules a catch-up over cached
  matches, bounded by a configurable unfinished automatic Download cap that
  defaults to 20.
- **An active before-download Identification gate.** Exact, Strong and Probable
  remain the default named set; stricter fixed sets can be selected beside the
  existing after-download gate. A change queues reconsideration and never turns
  the settings request itself into a SABnzbd submission.
- **Durable automatic decisions and Origins.** The Release view and Status
  explain gates, size, disallowed Indexers, held Videos, Review Queue entries,
  the automatic cap, Retry Budget and exhausted Releases. Downloads and
  Operation Log entries show Person or Automation, including every permitting
  rule; copied rule names survive rule deletion.

### Changed

- Newly identified Releases, Videos newly entering Wanted, and rule or gate
  catch-up all feed one bounded background Decide work set. Automatic
  submission reuses the manual reservation, NZB retrieval, SABnzbd category
  validation, retry budget and idempotency path.
- Removing a Video from Wanted marks its unfinished automatic Download
  `Abandoned`, stops following it and prevents a retry. It never pauses, retries
  or deletes the SABnzbd job, and it leaves anything already filed untouched.
- A Video already held in the Library in any Quality is never automatically
  upgraded in this first release. Favourite Sites, favourite Actors and Quality
  parsed from Release names are not automation inputs.

### Documentation

- Added an operator-facing description of catch-up, every automatic safety
  bound, forward-only rule changes, durable Origin and the exact Wanted-removal
  boundary.

**Before updating:** copy `/data`. Migrations only go forward, so an older image
cannot use a data directory after 0.9.0 has started against it.

## [0.8.0] - 2026-08-29

This release finishes the Reporting and Status slice. It adds separately
opted-in reporting to prdb and makes the complete local loop inspectable without
turning observation into more remote work.

### Added

- **Status follows the six-stage loop.** Sync from prdb, Sync from Indexers,
  Match, Decide, Download and File show their routine facts, work-set progress,
  seven-day named gate tallies, budgets and local liveness. Only repairable Gaps
  count in the headline; deliberate Brakes explain their choice and route to
  its owner. Cleared routine Gaps remain visible while their failed run remains
  in retained history.
- **Run now stays inside the scheduler.** Requests are accepted, deferred or
  refused visibly and cannot overlap. They never bypass the prdb Governor, an
  Indexer's Daily Query Budget, a permanent refusal or an empty work set.
- **Two independent Reporting channels.** Both default off. Fulfilments report
  the held state and truthfully rounded-down quality of locally held Wanted
  Videos; Confirmed Assignments report only exact file-to-Video decisions made
  by a person in the Review Queue. Delivery is governed, bounded, account-scoped
  and idempotent.
### Documentation

- Added a precise outbound-data and Reporting description, and updated the
  operator guide to distinguish Gaps from Brakes and the complete manual loop
  from Download automation, which remains unavailable.

**Before updating:** copy `/data`. Migrations only go forward, so an older image
cannot use a data directory after 0.8.0 has started against it.

## [0.7.1] - 2026-08-29

This patch release repairs NZB fetching against a real Newznab compatibility
case and makes the complete path from a wanted Video to a confirmed Download
visible without hunting through cached results or operational controls.

### Changed

- **A download-ready path is now visible from the catalogue to submission.**
  Video cards mark Releases that pass the real ranking and retry-budget rules,
  their action says `Download`, and the best eligible Release has a prominent
  action at the top of the Video's Release page. Cached-result and empty states
  now explain what background discovery has (and has not) found, while manual
  discovery controls sit in a secondary disclosure.

### Fixed

- **An HTTPS Indexer can now supply an HTTP NZB enclosure without blocking the
  Download.** Some Newznab services redirect that enclosure to the same host
  over HTTPS. prdb-fab now upgrades the first request itself, keeping the API
  key off plaintext HTTP while continuing to refuse redirects and HTTP
  enclosures on a different host.

**Before updating:** copy `/data`. Migrations only go forward, so an older image
cannot use a data directory after 0.7.1 has started against it.

## [0.7.0] - 2026-08-29

This release tightens the desktop-first workspace after an end-to-end UI and
repository review. Loading, navigation, tables and actions now remain legible
across desktop and mobile, while several unattended failure modes are contained
instead of stopping work or consuming unbounded resources.

### Added

- **Visible loading states throughout the workspace.** A waking or slow host no
  longer presents a blank document while access state or page data is being
  read.
- **Responsive table alternatives and mobile-safe actions.** Dense operational
  views expose their important facts without horizontal page overflow, and
  touch targets remain usable at narrow widths.

### Changed

- Release and detail links preserve the page and filter context they came from,
  so returning to a catalogue or library view no longer starts that search
  again.
- Artwork is fetched only as cards approach the viewport and stale artwork URLs
  are invalidated when their catalogue revision changes.
- Password changes share the installation-wide password-attempt limit with
  sign-in. Too many wrong current-password attempts pause further checks for up
  to five minutes instead of repeatedly running the password hash.

### Removed

- The development-only Walking Skeleton page and API have been retired. Its
  sample database table and scheduled routine are removed by the forward
  migration; they never held application data.

### Fixed

- **A site or title beginning with a dot no longer files into a hidden
  directory.** Names are stripped of leading dots so that a directory is not
  invisible to a media server's scanner, but the stripping ran once — so a name
  like `. .Example` lost its first dot, then the space behind it, and arrived
  on disk as `.Example` after all. A site that sanitised to nothing but a dot
  was worse: the site level vanished from the path entirely and the entry was
  filed directly under the library root. Names are now trimmed until nothing is
  left to trim. Entries already filed keep the paths they have; ADR 0017 records
  a filed path rather than recomputing it.
- **A lane no longer stops for good when something around a routine fails.** An
  exception from a routine was already that run's failure, but one from the work
  around it — reading what is due, recording what happened, opening a database
  connection — ended the lane's loop instead. The lane was then gone until the
  container restarted, with no failure, no Gap and nothing on any page saying
  so. Such a turn is now logged and the lane keeps turning.
- **A video whose container claims an impossible duration no longer jams
  filing.** ffprobe reports what the file claims, and a corrupt one can claim a
  number no counter holds; reading it threw, which failed the filing routine on
  every attempt and left the file stuck in front of everything behind it. The
  duration is now read as unknown, which is what it is.
- **An indexer answer larger than 32 MB is refused rather than buffered.** The
  indexer walk runs unattended, and an answer that size is not the thing being
  asked for. Artwork already had this ceiling; searches, capabilities and NZB
  downloads now have it too.
- **A page number past the end shows an empty page.** A number large enough to
  overflow the offset silently answered with the first page while reporting the
  number that had been asked for.

**Before updating:** copy `/data`. Migrations only go forward, so an older image
cannot use a data directory after 0.7.0 has started against it.

## [0.6.0] - 2026-08-29

Release discovery can now be inspected and prompted from the browser, and the
application navigation has been reorganised for a desktop workspace without
turning the mobile view into an overflowing version of it.

### Added

- **Release discovery controls on every Releases view.** The page shows the
  last completion or failure of each enabled Indexer's Wanted Sweep and the
  global Screening, Backwards Screening and Release Identification routines.
  *Run now* makes one routine due immediately while preserving its lane, the
  Governor and every Indexer query-budget limit.
- **A responsive application shell.** Desktop uses a persistent sidebar grouped
  into Discover and Fetch & build. Mobile uses direct destinations for What's
  New, Wanted, Downloads and Library plus a complete More sheet for Sites,
  Actors, Review Queue, Operation Log and Settings.

### Changed

- The active destination is visible throughout the application, Settings stays
  at the stable lower edge of the desktop sidebar, and the Review Queue count
  remains present in both layouts without giving an empty queue warning weight.
- The mobile navigation sheet traps keyboard focus, closes with Escape or its
  backdrop, and prevents the page behind it from scrolling while it is open.

### Fixed

- A Completed Download on the Releases view no longer says that Filing is
  absent; it now correctly says that the Download is waiting for collection.

### Operational boundary

- *Run now* schedules existing work; it never runs a routine inside the browser
  request and never bypasses pacing or an Indexer's Daily Query Budget.
- SABnzbd retry and delete remain under the person's control. Download
  automation and fulfilment reporting remain absent.

**Before updating:** copy `/data`. Migrations only go forward, so an older image
cannot use a data directory after 0.6.0 has started against it.

## [0.5.0] - 2026-08-29

Completed Downloads now cross the filesystem boundary into a visible,
repairable Library. Every unsafe outcome stops in a Review Queue rather than
being hidden or guessed through.

### Added

- **Collection and resumable Filing.** Supported Video Files are found
  recursively, probed once, identified through prdb, and filed into the
  Jellyfin Movies layout. Same-filesystem moves rename; cross-filesystem moves
  copy to a hidden destination-side temporary file, flush, compare every byte,
  rename, and only then delete the source.
- **Review Queue with exactly two universal exits.** Dismiss leaves a file
  untouched and Delete rechecks its path and size. Unidentified, Duplicate and
  Entry Missing additionally offer only File as, Replace and File as only copy.
  A File as choice records a durable Confirmed Assignment; Replace is performed
  and resumed by the serial File lane.
- **Library and Library Entry surfaces.** The held-only grid groups every
  Quality of a Video into one card and filters by title, Site, Actor and
  Quality. An entry shows recorded paths, file probe facts, prdb's non-deciding
  Consensus Runtime and its own operation history.
- **Operation Log**, a newest-first, paged audit surface for Filed, Replaced,
  Deleted and Tidied acts, searchable by path or file name.
- **Library settings.** The Library root can be checked again and fixed
  leftover deletion can be switched off without a restart.

### Changed

- Catalogue repair now refreshes changed `movie.nfo` and chosen cached
  `fanart.jpg` for held entries, without recomputing or renaming a recorded
  Video File path.
- Leftover deletion is enabled by default for both new and upgraded
  installations. It removes only `.nfo`, `.par2`, `.sfv`, `.srr`, `.url`,
  `.txt`, `.jpg` and `.png` from directory-shaped storage after every Video
  File has reached a decision; unknown files and single-file parents remain.

### Operational boundary

- prdb-fab owns the Library paths it records and the sidecar and image beside
  them. It does not scan arbitrary Library directories or rename old paths when
  catalogue metadata changes.
- SABnzbd is still written only through the initial `addfile`; retry and delete
  remain a person's responsibility. Automation and fulfilment reporting remain
  absent.

**Before updating:** copy `/data`. Migrations only go forward, so an older image
cannot use a data directory after 0.5.0 has started against it.

## [0.4.0] - 2026-08-28

Manual acquisition now reaches SABnzbd and remains visible after the click.
The tool records each attempt before submission, follows the job, and advances
through the ranked Releases within a three-attempt budget.

### Added

- **Confirmed Release submission.** An eligible Release on a Video can fetch
  its NZB and submit it to the configured SABnzbd category. The local Download
  reservation is durable before the remote write, and a lost answer is
  recovered only by one exact submitted-name match rather than by blindly
  submitting the same NZB again.
- **SABnzbd following every five seconds.** The poll asks the queue first and
  history only for missing job ids. Request failures preserve an unknown state;
  three consecutive successful absences report a likely deleted job. SABnzbd's
  status, failure message and stage log remain visible without translated text
  being used as control flow.
- **Automatic ranked retries with a three-Download budget per Video.** Rejected,
  failed, unusable, vanished, abandoned and empty Downloads all consume their
  Release and one attempt, then select the next ranked unconsumed Release. A
  spent budget and no eligible Releases left are shown as different outcomes.
- **Downloads**, a local-only, newest-first table with State and Indexer filters,
  SABnzbd evidence, origin and outstanding-since time. Its only action is a
  confirmed multi-selection *Stop following*.
- **Per-Video acquisition history on Releases.** The page shows attempts used,
  consumed Releases, the next ranked choice, and a confirmed reset that deletes
  only that Video's local Download history.

### Operational boundary

- **The only SABnzbd write is the initial `addfile`.** prdb-fab never calls
  SABnzbd retry or delete. Stopping following, resetting local history and every
  automatic failure decision leave SABnzbd's queue and history untouched.
- **Installation trouble spends nothing.** An unreachable or globally paused
  SABnzbd raises a Gap; it is not treated as a broken Release. A failed poll
  neither increments nor resets absence evidence.
- **Completed files are not collected in this version.** They remain in
  SABnzbd's configured Download Directory. Filing and any move into the library
  root arrive in a later version.

**Before updating:** copy `/data`. Migrations only go forward, so an older image
cannot use a data directory after 0.4.0 has started against it.

## [0.3.0] - 2026-08-28

Release discovery is now visible. The tool continuously extends a bounded
cache from each enabled Indexer, asks prdb what screened Release names belong
to, and presents the answers without downloading anything.

### Added

- **Release discovery from all four catalogue surfaces.** What's New, Wanted,
  Sites and Actors now open one shared Releases table for a selected Video,
  Site or Actor. Its context, filters and page are in the address, and every
  read comes from the local Catalogue and Indexer Cache rather than causing a
  browser request to contact an Indexer.
- **Sites and Actors as browse surfaces.** Both directories are locally
  searchable, lead to the shared artwork grid for their Videos, and can open
  Release discovery for the whole selection or for one Video.
- **The full Identification answer beside every cached Release:** Indexer,
  size, first seen, Identification State, Confidence and `matchedBy`. An
  ambiguous answer lists its Candidates without choosing one; a Site-Only Match
  names its Site and explicitly names no Video.
- **A continuously extended, bounded Indexer Cache.** Each enabled Indexer gets
  a resumable 90-day first walk, a recurring walk for what appears next, and a
  ceiling of 100,000 Releases. Examined rows nothing points at are evicted
  oldest first; unseen and still-wanted Releases are protected.
- **The Wanted Sweep**, which searches each Indexer directly for older Wanted
  Videos that cannot appear in the newest feed. It shares each Indexer's Daily
  Query Budget without letting the walk consume its reserved portion, and its
  search result is only a reason to ask prdb — never evidence of identity.

### Changed

- **Release discovery is the exact boundary of this version.** The UI states
  where the action would otherwise be that no NZB is fetched and nothing is
  written to SABnzbd. Downloads and filing remain absent rather than being
  implied by a row that can now be found and identified.

## [0.2.1] - 2026-08-27

### Fixed

- **Nothing was being read from prdb except the newest videos and the site
  list.** All five change feeds — the wanted list, both favourites, artwork and
  actors — failed on their very first request, so a fresh installation showed an
  empty wanted list and never learned about a video acquiring artwork. prdb
  requires a `since` on every feed request and refuses one without it; this
  tool expressed *start from the beginning* by sending no `since` at all, which
  is what prdb's own API document says is allowed. It now sends the beginning of
  time, which excludes nothing and is accepted. Feeds that had already been
  failing recover on their next run, with nothing to reset and nothing lost.

## [0.2.0] - 2026-08-27

The tool now knows what prdb knows. Setting up ends on your wanted list instead
of on a page apologising for not having one, and there are two things to look
at. Still nothing is searched for, downloaded or filed — that is the next
release, and this one is what it will be built on.

### Added

- **A local copy of the part of prdb you point it at**, kept up to date on its
  own: the videos prdb publishes, the sites and actors behind them, your wanted
  list and your favourites. It starts the minute a key is saved, reads backwards
  into what prdb published before your installation existed, and then keeps up
  with what is new. Nothing waits for it and there is no progress bar to sit in
  front of.
- **What's new**, which is where the tool now lands: prdb's newest videos as a
  grid, in prdb's own order. Where you are in it is in the address, so a page can
  be linked and a reload comes back to it.
- **Your wanted list**, as the same grid over what you have marked in prdb, most
  recently wanted first, with a link out to prdb on every card. Wanting happens
  in prdb: this reads that list and never writes to it. An empty list says which
  kind of empty it is — nothing marked, or not read yet.
- **Artwork**, one picture per video, kept on disk so that scrolling a grid does
  not fetch the same thumbnails again. Pictures for videos you want are fetched
  ahead of you looking; everything else is fetched the first time it is on
  screen. Bounded at 2 GiB, and what you want is never dropped to hold that.
- **It paces itself against your prdb plan**, read off prdb's own answers rather
  than configured. A plan too small for the schedule is said out loud in the log
  and answered by asking for less — the actors feed drops to daily, the images
  feed and what's new to hourly — rather than by quietly falling behind.

### Changed

- **Setting up ends on your wanted list**, with the first read of prdb already
  running behind it. The placeholder page that stood there is gone, along with
  its address.
- **A prdb key belonging to a different account replaces what belongs to the old
  one** — the wanted list, the favourites, and where their feeds had got to —
  and keeps the catalogue, which belongs to no account. You are asked before it
  happens, and told what will go.

### Fixed

- **The library root no longer warns about a copy that would be a rename.** The
  check asked which *mount* each path was reached through rather than which
  filesystem it is on, so a container given its downloads and its library as two
  bind mounts of one filesystem — the arrangement `docs/running-in-docker.md`
  recommends — was told that filing would copy every video and delete the
  original. It now compares the device the kernel reports, and the warning
  appears only when the two really are on different filesystems.

## [0.1.0] - 2026-08-27

The first release, and deliberately a small one: you can set a password,
configure the tool, and correct what you configured. The loop does not run —
nothing is synced, searched, downloaded, identified or filed, and a finished
setup is a tool that is ready and idle. What this release is for is the setup
path and the connections, tried against the real services on real hardware.

New, and the whole of what a user sees:

- **A password**, set at the first run and never shipped as a default. One
  field, no user name, and the form that sets it is offered only while no
  password exists — so whoever reaches the tool first claims it. A sign-in is
  rate-limited, and the session behind it survives a restart and can be ended.
  Over plain `http` the password travels in the clear, which
  `docs/running-in-docker.md` says plainly rather than papering over with cookie
  flags.
- **A guided setup** that asks for the prdb API key, SABnzbd, the indexers and
  the library root, in that order. Each step is stored the moment it is
  answered, so closing the tab costs nothing and a restarted container resumes
  on the same step. Setting up finishes and does not come back.
- **Every connection is checked against the real service before it is
  accepted**, and one that fails is not stored — no *continue anyway*. prdb
  answers with four different verdicts rather than one message; SABnzbd is
  checked with a call that actually carries the key; an indexer is checked with
  a real search, because most of them answer a capabilities call to anybody. The
  path from SABnzbd's finished folder into this container is verified rather
  than collected.
- **SABnzbd and the indexers can be skipped**, with what that costs said at the
  moment you skip it — and what is missing is recorded rather than forgotten.
  The prdb key and the library root cannot be skipped.
- **Settings**, at `/settings`: the same forms again, wrapped in *save*, with a
  route per connection and one per indexer. Keys are write-only — the field is
  empty with a marker saying one is set, and saving it empty keeps the stored
  key. Nothing needs a restart.
- **Changing the password** ends every other session at once, and asks for the
  current one to do it.
- **`FAB_RESET_PASSWORD=true`** clears the password and every session on the
  next start and leaves every other credential standing, for when the password
  is lost and the browser cannot help. It has to be removed again afterwards,
  and the log says so.

Underneath it, and what the rest is being built on:

- **Four projects and one reference direction**, with `Core` holding the rules
  and reaching nothing. Five architecture tests fail the build on a violation
  that would otherwise compile and run: a dependency in `Core`, a library
  depending on the host, `Core` touching the filesystem, anything reading the
  clock without `TimeProvider`, and a whole URL in a log message.
- **SQLite opened in WAL**, with `synchronous`, `busy_timeout` and
  `foreign_keys` set on every connection rather than once at startup, because
  the pool hands a connection back in whatever state it was left in.
- **A schedule**: a routine row that is the only truth about what is due, one
  worker per lane, a run log capped at fifty runs per routine, and three
  outcomes — succeeded, failed, and interrupted by a restart. A tick that found
  nothing to do is not a run and is not recorded.
- **Logging to two places at once**: the container's output and a rolling file
  under `/data/logs/`, capped near a hundred megabytes, so that sending a log is
  copying a file. `Logging__LogLevel__Prdb.Fab=Debug` turns the tool's own
  reasoning on. The first line names the version that produced the log.
- **An API the frontend's types are generated from**, committed, with CI failing
  when the two drift apart.
- **An image for linux/amd64 and linux/arm64** that drops to `PUID:PGID`, leaves
  the rest of the media alone, and stops when it is asked to. CI starts it on
  both architectures rather than only building it.
