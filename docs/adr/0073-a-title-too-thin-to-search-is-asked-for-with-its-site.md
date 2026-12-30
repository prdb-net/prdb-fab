# A title too thin to search is asked for with its Site

This amends
[ADR 0024](0024-the-wanted-sweep-asks-with-a-title-from-a-reserved-share-of-the-budget.md),
which refused to search for a title of one word, or a word and a number, and
rejected adding the Site to rescue it. It applies to the Wanted Sweep and to
the Manual Search of
[ADR 0049](0049-manual-search-is-durable-video-scoped-scheduled-work.md) alike.

## Why the refusal no longer holds

ADR 0024 kept the Site out because prdb and the scene may spell it differently,
and an AND term that fails on a spelling turns an answer into silence. That is
a good reason not to add it to a title that works alone. For a title that is
not searched for at all, silence is already the outcome, so a misspelled Site
costs one request and loses nothing.

Some Sites title most of their Videos with a single word. There the rule did
not skip an odd Video; it made direct search useless for the whole Site.

## The query

A title that can stand alone is sent alone, exactly as before. Otherwise the
query is the Site followed by the title, both reduced to words the same way,
and it has to pass the same test: two words with letters and four characters.

The title must also bring a word with letters that the Site does not carry.
`3`, or a title that only repeats the Site, would ask for everything the Site
ever released, which is the broad query ADR 0024 set out to prevent. Those
Videos, and a thin title whose Site is not known here yet, are still not
searched for. Manual Search says so.

## Consequences

- The Site is a term in a query, never evidence. What comes back is identified
  by prdb like any other Release.
- More Wanted Videos count towards the Wanted Sweep's demand and its share of
  the Daily Query Budget. The cadence and the per-run limit are unchanged.
