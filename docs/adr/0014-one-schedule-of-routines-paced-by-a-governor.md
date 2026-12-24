# One schedule of routines, paced by a governor

Everything the tool does on its own is a **routine** in one table, with its own
cadence, its own resumable position and its own record of when it last
succeeded. Cadences are fixed numbers rather than numbers derived from the rate
limit, and a **governor** defers a prdb request when the budget is short. The
schedule covers more than the sync: matching, repair, artwork, reporting and
identification are routines too, because "is anything broken" is a question
about all of them.

## Why fixed cadences and not derived ones

The numeric value of prdb's `hourly.limit` is in no document. It is read from
the response headers at runtime, which invites a schedule that sizes itself
against whatever the key turns out to allow. That is rejected. A derived
schedule makes two installations on the same plan behave differently, and makes
"why did it not poll" unanswerable — the tool would be reasoning about a number
nobody can see. A fixed table plus a governor degrades visibly and identically
everywhere.

The idle profile is about nine requests an hour:

| Routine | Cadence |
|---|---|
| What's New (`GET /videos`, `CreatedAfter`) | 15 min |
| `/videos/images/changes` | 30 min |
| `/wanted-videos/changes`, `/favorite-sites/changes`, `/favorite-actors/changes` | 60 min |
| `/actors/changes` | 6 h |
| `GET /sites` with `If-None-Match` | 24 h |
| Repair (`POST /videos/batch`) | budget, not cadence — see below |
| Indexer walk, per indexer | 15 min |
| Wanted sweep, per indexer | 15 min |
| SABnzbd, while anything is outstanding | 5 s |
| SABnzbd reachability, while nothing is | 5 min |

The five feeds are the five ADR 0013 left standing. Repair keeps the shape that
ADR left it — steered by a budget — and the number is now fixed: it may spend
whatever holds hourly usage under half of `hourly.limit`, and at least one
request per run so a small plan still makes progress.

## Why a wanted sweep exists at all

An indexer walk sees only what is new. A video wanted for three years was posted
long ago and sorts hundreds of pages down, and no implementation can order
results by when it was indexed, so the walk will never reach it — not slowly,
never. Without a second routine that searches for wanted videos by name, the
tool cannot find anything that predates its installation, which is most of what
a wanted list holds.

It sweeps the least-recently-searched wanted videos, five per run per indexer.
That is twenty an hour, so a list of five hundred comes round daily, and it is
far and away the most expensive thing the tool does against an indexer — which
is what the per-indexer daily query budget exists to bound. `VISION.md`'s
promise that indexers are not searched live survives: the scheduler searches,
the cache answers, and the user waits for neither.

## Why intervals are not settings

An interval is a control with no correct value, and every number above follows
from a budget the tool reads for itself. Exposing them invites a user to break
their own rate limit and then report it as a bug. Two controls remain, both
because the tool genuinely cannot know the answer: a **daily query budget per
indexer**, since Newznab quotas belong to the user's account and three of the
five surveyed implementations report nothing at all, and enable/disable per
indexer, which `VISION.md` already promised.

## Why three lanes

One worker would put a five-second obligation behind a repair pass that runs for
minutes. Routines run in three serial lanes instead — **live** (SABnzbd polling
and reachability), **sync** (prdb feeds, indexer walks, the wanted sweep) and
**bulk** (backfills, repair, restore verification). Each lane runs one routine at
a time, so each stays predictable. ADR 0004's single writer is untouched: writes
are short and batched, and no transaction spans an HTTP call.

(*Amended by
[ADR 0026](0026-filing-is-three-routines-over-one-arriving-file.md), which adds
a fourth lane, **file**, holding filing alone. The argument above is made
against minutes; a cross-filesystem copy of a 40 GB release is hours, and the
bulk lane holds collecting, so filing there would stop the tool noticing that
any other download had finished for as long as one large move ran. That ADR also
adds two routines — identifying arriving files (sync) and filing (file) — whose
cadences it deliberately does not fix, because what makes each of them due is
the arrival of rows rather than a clock.*)

(*Amended again by
[ADR 0030](0030-artwork-is-cached-by-image-id-fetched-for-what-is-pinned-and-on-sight-for-the-rest.md),
which adds one routine to the **bulk** lane: fetching the artwork of pinned
catalogue videos and evicting the unpinned part of the cache down to its
ceiling. It is deliberately not folded into ADR 0013's repair pass, which is
steered by a prdb request budget this work never spends. Its cadence is left
with the same open question, and its work set is a query over a state.*)

(*The open question is closed by
[ADR 0032](0032-a-routine-with-a-work-set-is-due-when-the-set-is-not-empty.md).
Those six keep the row and the cadence below; for them the cadence is an **idle
tick** — how often to look, not how often to act — at 10 s in the sync and file
lanes and 30 s in bulk. A set that is not empty makes the routine due, a run is
bounded and yields its lane, and the routine is then immediately due again, so a
lane round-robins rather than letting one routine drain. The resumable position
narrows to the one-shot routines; none of the six keeps one. Backoff, the
three-failure Gap, the scarcity order, *run now* and the restart spread are all
unchanged.*)

## Consequences

- **Backoff and Gap are different mechanisms.** Backoff is the routine's own
  interval doubled per failure, capped at an hour, reset on success; a `429`
  with `Retry-After` overrides it exactly, and prdb's fail-closed `503` is
  ordinary backoff. A **Gap** is raised after three consecutive failures and
  carries the age of the last success, which is the job ADR 0013 gave it. A
  permanent refusal — prdb `403` or `401`, an indexer rejecting its key — is a
  Gap at once and stops the routine, since retrying a settled answer buys
  nothing.
- **A plan too small for the schedule is a named condition, not starvation.**
  If the discovered limit cannot carry the idle profile, load is shed in a fixed
  documented order — actors to 24 h, images and What's New to 60 min, repair to
  its minimum — and a Gap says the plan does not carry the schedule. Without
  this the governor would defer everything forever while nothing ever failed:
  the same silent-failure shape ADR 0006, 0007, 0008 and 0010 each contributed
  one of to the sync status page.
- **Scarcity has a fixed order of precedence**: `POST /videos/identify` first,
  because a file that has arrived is waiting on it to be filed; then writes,
  which are rare and which ADR 0013 already queues; then the user feeds, What's
  New, images, actors, sites; then repair.
- **A restart spreads its overdue routines** across the smaller of their own
  interval and five minutes, so an update does not fire every routine at prdb
  and every indexer at once. The live lane is exempt and starts immediately,
  because a download in flight must be picked up at once. A routine that died
  mid-run resumes from its position.
- **An indexer walk that hits its paging ceiling before reaching its watermark
  knows the window it missed**, and creates a one-shot catch-up routine over
  exactly that window using `maxage=`, which filters on the field the results
  are sorted by. It is not a Gap — nothing is broken, it is merely unfinished,
  the distinction ADR 0013 drew for the backfill. This is only schedulable
  because it is a row rather than a log line.
- **Bootstrap is not a state of the application.** The first walk of an indexer,
  the What's New backfill and the actors drain are one-shot routines that carry
  a position and retire when done, running beside the recurring ones from the
  first minute rather than before them.
- **Running something now is not a second path.** "Run now" sets the routine's
  due time to now and nothing else, so a forced run still passes the governor
  and is deferred under pressure like any other — otherwise the one control
  holding the rate limit would be the one control a person can bypass.
- **The schema gains two tables**: a routine, holding cadence, position, lane,
  last success, last failure and consecutive failures; and a run log capped at
  the last fifty runs per routine. Neither is exported — ADR 0009 takes only
  what cannot be fetched again, and a run log refetches itself by running.

## Amendment: Ignore cadence

Ignored Sites use UserFeeds precedence and the same hourly cadence as Wanted and
Favourites. Backlog pages yield and resume after ten seconds. The idle profile
adds one request per hour, approximately 10.21 requests/hour; the account feeds
are not shed. Status includes `prdb.ignored-sites` alongside other prdb routines
and shows its last success/failure/deferral. Site and Video surfaces explain a
known restriction. The Ignore list was managed only at prdb until
[ADR 0070](0070-a-site-is-ignored-here-and-its-videos-are-no-longer-offered.md).

## Amendment: Site change cadence and handoff

The Site change feed runs hourly at Sites precedence in the Sync lane, with one
page of up to 1,000 items per turn. `hasMore` schedules the next turn in ten
seconds for both baseline and backlog. The legacy daily Site list is a one-shot
handoff routine and is excluded from the steady idle profile; completion retires
it. The profile replaces its 1/24 request per hour with one, totaling roughly
11.17 requests/hour. Status exposes the change routine and durable cursor while
baseline is underway. Deferral and failure preserve applied progress without
claiming a complete baseline.

## Amendment: Video change schedule and budget

Video changes run every thirty minutes in Sync, below discovery and above the
image feed, with an 18% hourly reserve (`CatalogueChanges`). One turn applies
at most 1,000 received rows, then yields; a backlog resumes after ten seconds.
Baseline reconciliation remains in Bulk at the existing repair budget. On a
small plan, Video changes shed to hourly alongside images and discovery. The
steady profile adds two requests/hour, approximately 13.17 in total; baseline,
recovery and historical backlog are work rather than idle demand.

Status reports baseline completion, the post-apply server bound, observed lag
and whether fallback repair is active. Cursor progress commits after application;
a Governor deferral changes neither cursor nor coverage. Missing envelopes do
not manufacture freshness.

## Amendment: shared hourly and rolling monthly windows

The Governor now admits against **both** account-wide counters. Before work
starts, and after counters age by a minute, it reads the unmetered `/rate-limit`
through the generated SDK and the same governed transport. Refresh attempts are
bounded to once per minute and obey authentication refusal and `Retry-After`.
Missing readings defer work; a restart or changed key must read remote counters.
An oldest-slot expiry never creates a full local allowance. Serial transport
admission debits capacity before sending, including requests with lost answers.

Hourly reserves keep their existing staircase. Monthly reserves for foreground
and feed work are capped at 10% of the reported limit. Background repair and
Release Identification protect at least the ordinary thirty-day idle demand
as well as that reserve. They share pacing: at most half the reported hourly
limit and 80% of remaining monthly capacity after ordinary idle demand is
reserved, spread across another thirty days. A bounded initial
burst of 1% of the hourly limit (one to twenty requests) makes bootstrap useful;
credits then accrue only at that conservative pace. Other account clients reduce
observed counters and hence throughput. This is a bounded target, not a forecast
of external use or a promise that a particular plan can sustain all demand.

## Amendment: background Identification is below account and arrived-file work

An arrived file retains `Identification` precedence. Cached Release names and
all their dependent detail reads use `ReleaseIdentification`, the same hourly
reserve and paced background pool as repair. A backlog can no longer consume
capacity protected for account feeds, writes, direct acquisition and arrived
files. Every bounded turn still yields its lane. On first successful key save,
and a confirmed account change, account feeds are made due immediately through
the normal schedule; ordinary settings saves preserve feed cursors and due times.

## Amendment: protected Indexer demand

The Daily Query Budget is now divided by purpose: head polling, minimum-window
repair, Wanted/Manual Search, and working/optional history. Remaining head calls
are forecast from measured pages per poll and the remaining fifteen-minute
slots before UTC midnight. Minimum repair is protected next, from observed pass
cost; searchable Wanted demand is bounded by five per remaining poll and Manual
Search by unfinished requests. Optional history yields first. Unknown minimum
cost is explicitly a lower bound, not proof that the configured budget fits.
Counters and admission update atomically across lanes, reset at UTC midnight,
and survive restart. Refusals still spend the admitted query. Very small plans
retain head polling and report a minimum-capacity shortfall instead of reserving
every request for an impossible complete pass.


The ordinary idle demand is checked against the monthly limit as well as the
hourly limit. An insufficient monthly plan triggers the same documented feed
shedding and an explicit Status shortfall. Serialized SDK operations cover key
selection, the unmetered snapshot, parsing and the metered request; this prevents
a concurrent key change or an older snapshot from restoring capacity over a
newer response. No transaction spans any of those remote calls.

A minimum proof that will expire before the next UTC midnight reserves its next
pass in advance. Only committed range progress reduces that reservation;
abandoned attempts and yesterday's spent counter cannot stand in for progress.
A deferred larger range wakes no later than minimum-proof expiry, and even a
completed optional pass schedules the next check from the minimum's proof time.
This prevents search/history reservations or a midnight wait from starving a
minimum that the configured Daily Query Budget can actually sustain.

## Amendment: discovered plans, automatic polling and a useful initial burst

The fixed-cadence rejection and the previous reserve staircase are superseded.
The API now publishes subscriptions through `/user-identity` and authoritative
hourly and rolling **31-day** counters through the unmetered `/rate-limit`.
Package titles describe the account; they never select numeric limits. Server
configuration can override package defaults. Key verification records the title;
a daily scheduled account read refreshes it, and startup schedules that read
again because the displayed identity is process-local. A changed key clears
both the old identity and all local pacing state.

All unattended calls preserve **20% of each reported limit**, including arrived
file work. Explicit key verification remains available to recover a connection.
There is no manual quota field. Background repair and Release Identification
additionally preserve the adapted recurring demand (one hour in the hourly
window, one day in the monthly window). Reserving another full month on top of
usage already inside the rolling counter would starve small plans after expiry. Serial admission, lost-response
debits, shared counters, refresh bounds and Retry-After remain mandatory.

Recurring polling is multiplied by the larger of one, hourly demand divided by
40% of the hourly limit, and 31-day demand divided by 40% of the monthly limit.
The forecast includes the account read and an interested user-preview feed.
This preserves the relative feed cadences and leaves space for useful work even
on Plus; simply slowing three low-priority feeds could not make its 1,000-request
monthly plan sustainable. Work-set checks and paginated continuations are not
slowed by this multiplier; every network request still passes admission.

The background rate is the smaller of the hourly and 31-day capacities after
20% reserve and recurring demand. It is calculated from the reported **limits**,
not by repeatedly spreading a shrinking remaining balance across a new month.
The initial credit is bounded by 200 requests, 20% of the hourly limit and 2% of
remaining monthly headroom after reserves. Subsequent credit accrues at that
rate. A restart may offer that bounded credit again, but never bypasses remote
counters or reservations. This is a pacing target, not a forecast of another
client's future consumption. An oversized continuing backlog can still wait.

Status reports the observed subscription, both actual limits, the reserve and
polling multiplier. Adapting to a small plan is a Brake rather than a Gap. A
pending Release Identification backlog is also a Brake with its visible count;
failed routines still independently raise Gaps. No complete coverage or completed
identification is claimed merely because a wait is deliberate.

## Amendment: Wanted cadence follows the active subscription

The hourly Wanted target is superseded by thirty minutes for Basic/Plus,
fifteen minutes for Premium and five minutes for Ultra. Stable package
identifiers from `/user-identity` select this target, never numeric quotas.
The part before a billing suffix such as `-monthly` or `-yearly` names the tier;
unknown or missing packages use thirty minutes. When several packages are
active, the fastest target wins. Key verification, the daily account routine
and its startup refresh update the selection; a changed key clears it.

This reopens the earlier rule that subscriptions only describe the account.
Wanted intent is the input a person waits on for automatic acquisition, so a
higher subscription should bring it in sooner. Favourites and the other feeds
keep their existing targets. There is still no interval setting.

The idle-demand forecast, polling multiplier, background reservation and Status
all include the selected Wanted cadence. The same hourly and rolling 31-day
budget adaptation remains in effect: these are target intervals, and small or
overridden account limits can require slower polling. No package name bypasses
admission, the 20% reserve or Retry-After. In particular, a 1,000-request monthly
Plus allowance cannot sustain even the 1,488 Wanted polls implied by thirty
minutes across 31 days, before any other work. Backlog continuations still
resume after ten seconds through the governed scheduler.

## Amendment: compact browse Sync controls

Wanted, Actors and Sites offer a manual Sync through the same Run now path.
Actors includes its Favourite feed and uses the bootstrap routine while it
exists; Sites includes Favourites and Ignored Sites. Reading their indicators
only reads local rows. Completion refreshes the affected browse queries.

Each change-feed cursor records whether the last valid page had more work and
when a complete response was last applied. A nonempty final page can prove
completion even though its cursor still carries a UUID. Partial or invalid
responses never manufacture freshness. The compact green check requires all
feeds behind the surface to be complete, within their scheduled cadence, and
free of pending requests, failures and active deferrals. Waiting and failure
states retain the time of the last complete sync and link to Status.
