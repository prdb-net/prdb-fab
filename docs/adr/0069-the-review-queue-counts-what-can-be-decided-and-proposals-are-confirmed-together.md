# The review queue counts what can be decided, and proposals are confirmed together

The review queue is offered by what a person can do about a file, not by why the
tool stopped. Files nothing can be assigned to stay in it, out of sight and out
of the count. What prdb proposes is confirmed for several files at once.

This reopens three points of
[ADR 0022](0022-a-queue-entry-is-one-unmoved-file-with-one-reason-and-a-confirmation-outlives-it.md):
the filter on the reason, the count of every open entry, and *no bulk confirm
across several videos*. The reasons themselves, their order, their exits and the
Confirmed Assignment are unchanged.

## Why the reason was the wrong thing to show

ADR 0022 made `Unidentified` one reason because its exits are identical. For the
schema that holds. For the person it put three different situations under one
word: a file prdb names a Video for and is probably right about, a file with
several candidates, and a file prdb knows nothing about. The first is most of
the queue and takes a glance. The last usually cannot be decided at all, and the
two were listed, counted and worded the same.

So an entry also belongs to one of four groups, derived from what the row
already holds:

| Group | Which entries | What is asked |
|---|---|---|
| `Proposed` | `Unidentified`, with a Proposed Video | yes or no |
| `Candidates` | `Unidentified`, with candidates only | which one |
| `Library` | `Duplicate`, `IdenticalFile`, `EntryMissing` | what becomes of the held copy |
| `NoMatch` | `Unidentified` with neither, and `UnreadableQuality` | nothing |

Nothing is stored. The group follows from the reason, the video and the
candidates, and a column would be a second account of them.

## What is counted

The count answers *is anything waiting for me*. For a file with no video to
assign the answer is no, and a number that never reaches zero is one people stop
reading. `NoMatch` is therefore left out of the count in the navigation, on the
status page and in the webhook, and out of the list until it is asked for.

It is not hidden: the queue shows its size as a filter of its own, and the
status page states it as a fact. A person who recognises such a file can still
search prdb and name the Video, and Delete and Dismiss are there as everywhere.
Following one Download into the queue shows all of its files, because that
question is about the Download.

`UnreadableQuality` is among them because ADR 0022 gives it no acting exit
either. `IdenticalFile` has none and is still counted: the Library answered for
it, and deleting the second copy is a real decision.

## Files without a match are asked about again

Out of the count means nobody is told to look, so the tool has to. ADR 0022 and
[ADR 0026](0026-filing-is-three-routines-over-one-arriving-file.md) left a
file's own failure to a person and never retried it. For *no named video* that
no longer holds.

A Release prdb does not know is asked about once
([ADR 0023](0023-nothing-local-identifies-anything-and-a-pre-name-is-only-a-reason-to-ask.md)):
its name never changes, and a Video added later is found by the backwards
search. A file also carries an `osHash`, and prdb learns those from other people
at any time without anything changing here. Only asking finds out.

- **Which.** Open entries that are `Unidentified` with no video and no
  candidates, including those where prdb knows only the Site. An unreadable
  quality is a fact about the file, and several candidates are a question for a
  person.
- **When.** One day after the first answer, then two, then four, then every
  seven days, for as long as the entry is open. A file that waited before this
  existed is asked about at once.
- **At what cost.** Up to 200 files share one request, taken from the paced
  background pool, so it gives way to everything else. A routine of its own does
  it: a deferral there must not hold up a file that has just arrived.

The answer goes through the same gate as the first one. `Exact` or `Strong`
files the file without asking, `Probable` puts it under *To confirm*, and it is
counted from then on. For an existing collection the preview is prepared again
and nothing moves without its approval. The same nothing changes only when to
ask next, and is not recorded as an outcome of the gate. A file decided or
dismissed while prdb was answering keeps what the person did.

How often and when are kept in a table of their own, which is not exported: it
is a pace, and losing it costs one early question.

## Proposals are asked about again too

Amended after prdb began to answer `Strong` where a name carries the Site, the
release date and part of the title or a credited actor. Files already waiting
under *To confirm* had been asked under the old rule and would have stayed
there. The reasoning above holds for them as well: prdb learns hashes and names
at any time, and only asking finds out.

So an open entry with a Proposed Video is asked about at the same pace, by the
same routine. An answer the gate admits files it, a different Video replaces the
proposal, and an answer that names nothing takes the proposal back. The same
Video at the same confidence changes only when to ask next. A new answer starts
the pace over.

A proposal made from preview-hash evidence
([ADR 0062](0062-a-preview-hash-binding-is-evidence-and-prdbs-answer-is-still-the-authority.md))
is left alone, because prdb's own ladder named nothing for it.

The gate itself is unchanged. What is certain enough to file is said by prdb and
not decided here.

## Why proposals may be confirmed together

ADR 0022 refused this because a person vouches for each assignment. That still
holds, and it is why the queue confirms nothing on its own and offers no
*confirm everything*. What changed is that a row now carries what the judgement
needs: the file's five frames, name and runtime beside the Video's artwork,
title, date and consensus runtime. Selecting a page and pressing once is then
the same judgement made faster.

Three things keep it that judgement:

- **Only what is on the page.** One press selects at most the page being read.
- **The Video that was seen.** Each file is sent with the Video shown for it. If
  the proposal has changed since, that file is refused and the others go ahead.
- **Nothing is asked of prdb.** The proposal arrived with its details, so fifty
  confirmations cost no request. A Video the Catalogue holds incompletely, or
  that prdb has withdrawn, is refused here and decided on its own, where prdb is
  asked again.

Each confirmation is an ordinary Confirmed Assignment and goes through the
ordinary filing checks. It can come back as a `Duplicate`, which the row says
beforehand where it is already known.

## Five frames, in a list

[ADR 0053](0053-review-shows-five-frames-and-never-streams-an-arriving-file.md)
has one bounded decode per file looked at, never several competing ones. A list
would break that by showing fifty files, so only rows near the screen ask for
their sheet, two at a time, and a row scrolled past gives up its turn.

## Considered options

**Let the gate admit `Probable`.** It would empty the queue without anybody
looking, and [ADR 0006](0006-acting-alone-needs-a-named-video-and-an-allowed-confidence.md)
allows a setting that low. Not taken here: the choices offered stop at `Strong`,
and *usually right* is the case for making yes cheap, not for skipping the
question. A wrong file is repaired by hand.

**Preselect every proposal.** One press fewer. Rejected: a selection nobody made
is a poor thing to vouch for, and selecting the page is one press.

**Remove files without a match from the queue.** Rejected: something has to
answer for a file still lying in the download directory, and tidy-up waits for
it.

**Confirm across all pages.** Rejected under *only what is on the page*.
