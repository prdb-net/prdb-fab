import { useMemo, useState, type ReactNode } from 'react'
import { useMutation, useQueryClient, type UseInfiniteQueryResult } from '@tanstack/react-query'
import { Link, useLocation } from 'react-router'

import { loadLatestVideos, type AccountPreferenceVerdict, type CatalogueFillView, type Directory, type VideoCard, type VideoSelection } from '../api/client.ts'
import type { GridData } from '../ui/gridQuery.ts'
import { Icon } from '../ui/Icon.tsx'
import list from '../ui/List.module.css'
import { ListOrder, ListPage, ListResults } from '../ui/ListPage.tsx'
import { useListAddress } from '../ui/paging.ts'
import { SearchField } from '../ui/SearchField.tsx'
import { StartedDownload, useGridActivity } from './activity.ts'
import { ArtworkFallback, CachedArtwork, Card, CardGridLoading, Grid } from './Grid.tsx'
import gridStyles from './Grid.module.css'
import { PreferenceMark, PreferenceProblem } from './PreferenceButton.tsx'
import { PreviewOverlay } from './Preview.tsx'
import { usePreview } from './preview.ts'
import styles from './ContextBrowse.module.css'
import { usePreference } from './toggle.ts'
import { browseFilters, periodLabel } from './videoChoices.ts'
import { FansFilter, VideoFilters } from './VideoFilters.tsx'

export type DirectoryScope = 'Favourites' | 'All' | 'Ignored'

/** Favourites or everything, which both directories are asked in the same way. */
export function ScopeControl<Scope extends DirectoryScope>({ of, scope, scopes, choose }: {
  of: string
  scope: Scope
  scopes: readonly Scope[]
  choose: (scope: Scope) => void
}) {
  return (
    <div aria-label={`${of} shown`} className={list.segmented} role="group">
      {scopes.map((value) => (
        <button aria-pressed={scope === value} key={value} onClick={() => choose(value)} type="button">{value}</button>
      ))}
    </div>
  )
}

/** A Site or an Actor, as the same card every Video has. */
export function DirectoryCard({
  title,
  facts,
  note,
  artworkPath,
  to,
  releasesTo,
  favourite,
  writeFavourite,
  unignore,
}: {
  title: string
  facts: string
  note?: string
  artworkPath: string | null
  to: string
  releasesTo: string
  favourite: boolean
  writeFavourite: (desired: boolean) => Promise<AccountPreferenceVerdict>
  /** The way back for an ignored Site, which cannot be a Favourite and so carries no heart. */
  unignore?: ReactNode
}) {
  const preference = usePreference(favourite, writeFavourite)

  return (
    <Card
      artwork={artworkPath
        ? <CachedArtwork path={artworkPath} title={title} />
        : <span className={gridStyles.frame}><ArtworkFallback title={title} /></span>}
      actions={unignore}
      mark={!unignore && (
        <PreferenceMark
          icon="favourite"
          label={favourite ? `Remove ${title} from Favourites` : `Add ${title} to Favourites`}
          preference={preference}
        />
      )}
      menu={(
        <Link aria-label={`View Releases for ${title}`} className={styles.releases} title="View Releases" to={releasesTo}>
          <Icon name="releases" />
        </Link>
      )}
      meta={<span className={gridStyles.site} title={facts}>{facts}</span>}
      note={note}
      problem={<PreferenceProblem preference={preference} />}
      title={title}
      to={to}
    />
  )
}

/** What an empty directory says, which depends on whether it was only asked for Favourites. */
export function DirectoryEmpty({ noun, scope, filtered = false, showAll }: {
  noun: string
  scope: DirectoryScope
  filtered?: boolean
  showAll: () => void
}) {
  if (scope === 'Ignored' && !filtered) {
    return (
      <>
        <strong>No {noun}s are ignored.</strong>
        <p>Ignore a {noun} from the menu of one of its Videos or on its own page, and its Videos are no longer offered.</p>
      </>
    )
  }

  return scope === 'Favourites' ? (
    <>
      <strong>No favourite {noun}s here.</strong>
      <p>Mark a {noun} as a Favourite with the heart on its picture, or look through all of them.</p>
      <button className={list.button} onClick={showAll} type="button">Show all {noun}s</button>
    </>
  ) : <strong>No {noun}s match these filters.</strong>
}

/** Only this explicit request can extend the local Catalogue for a Site or Actor. */
export function CatalogueFill({ directory, id, progress }: {
  directory: Directory
  id: string
  progress?: CatalogueFillView | null
}) {
  const queries = useQueryClient()
  const load = useMutation({
    mutationFn: () => loadLatestVideos(directory, id),
    onSuccess: () => queries.invalidateQueries({ queryKey: ['catalogue', directory, id] }),
  })
  const limit = Number(progress?.limit ?? 500)
  return (
    <div className={styles.catalogueFill}>
      <button disabled={load.isPending || progress?.active} onClick={() => load.mutate()} type="button">
        {progress?.active ? 'Loading latest Videos…' : load.isPending ? 'Starting…' : `Load latest ${limit} Videos`}
      </button>
      {progress?.active && <span role="status">{Number(progress.videosSeen)} of up to {limit} read</span>}
      {!progress?.active && progress?.completedAt && (
        <span>Last loaded {new Date(progress.completedAt).toLocaleString()} · {Number(progress.videosSeen)} Videos</span>
      )}
      {load.isError && <span role="alert">{load.error.message}</span>}
    </div>
  )
}

/** The frame of one Site's or one Actor's Videos. */
export function ContextPage({
  title,
  back,
  busy,
  total,
  releasesTo,
  favourite,
  detail,
  selection,
  actor = false,
  search,
  children,
}: {
  title: string
  back: { to: string; label: string }
  busy: boolean
  total: number
  releasesTo: string
  favourite: ReactNode
  detail?: ReactNode
  selection: VideoSelection
  actor?: boolean
  search: string
  children: ReactNode
}) {
  const { change } = useListAddress()
  const { date, filter, days, through, platform } = selection
  const order = (
    <ListOrder label="Order" value={date} onChange={(value) => change({ date: value === 'Added' ? 'Added' : null })}>
      <option value="Released">Latest releases</option>
      <option value="Added">Recently added</option>
    </ListOrder>
  )
  return (
    <ListPage
      back={back}
      order={order}
      aside={<>{favourite}<Link className={styles.releasesLink} to={releasesTo}>View Releases</Link></>}
      busy={busy}
      count={`${total.toLocaleString('en')} ${total === 1 ? 'video' : 'videos'}`}
      title={title}
    >
      {detail}
      {days && (
        <div className={styles.window}>
          <span>{date === 'Added' ? 'Added to prdb' : 'Released'} · {periodLabel(days, through)}</span>
          <button
            className={list.button}
            onClick={() => change({ days: null, through: null, date: null, filter: null, held: null, ready: null, search: null, platform: null })}
            type="button"
          >Show all videos</button>
        </div>
      )}
      <div className={list.controls}>
        <SearchField apply={(value) => change({ search: value })} label={`Search videos of ${title}`} placeholder="Search video titles…" value={search} />
      </div>
      <VideoFilters choices={browseFilters} filter={filter} order={order}>
        {(actor || platform !== 'All') && <FansFilter platform={platform} />}
      </VideoFilters>
      {children}
    </ListPage>
  )
}

type VideoList<T> = {
  query: UseInfiniteQueryResult<GridData<T, VideoCard>>
  includeSite?: boolean
  /** This filter drops a Video as soon as its Download is recorded. */
  keepCard?: boolean
  of: string
  empty: ReactNode
}

/** A new search or filter starts a new list. Scrolling and opening the Preview keep it. */
export function VideoResults<T>(props: VideoList<T>) {
  const location = useLocation()
  const key = new URLSearchParams(location.search)
  key.delete('preview')
  key.delete('page')
  return <VideoListContent {...props} key={key.toString()} />
}

const none: VideoCard[] = []

function VideoListContent<T>({ query, includeSite, keepCard = false, of, empty }: VideoList<T>) {
  const location = useLocation()
  const { open, openPreview } = usePreview()
  const returnTo = location.pathname + location.search
  const items = query.data?.items ?? none
  const { grid, states, mark } = useGridActivity(items)
  // Keep the receipt at the clicked position. The server still counts and
  // pages only matching rows, including when a filtered list becomes empty.
  const [started, setStarted] = useState<{ video: VideoCard; index: number }[]>([])
  const display = useMemo(() => {
    let starts = query.data?.starts ?? []
    if (!started.length) return { items, starts }
    const listed = new Set(items.map((video) => video.prdbId))
    const videos = items.slice()
    for (const receipt of started) {
      if (listed.has(receipt.video.prdbId)) continue
      videos.splice(receipt.index, 0, receipt.video)
      starts = starts.map((batch) => batch.index >= receipt.index ? { ...batch, index: batch.index + 1 } : batch)
    }
    return { items: videos, starts }
  }, [items, started, query.data?.starts])
  const filtered = keepCard ? display.items : null
  const downloads = useMemo(() => ({
    keepCard: filtered !== null,
    remember(video: VideoCard) {
      mark(video)
      if (!filtered) return
      const index = filtered.findIndex((item) => item.prdbId === video.prdbId)
      if (index < 0) return
      setStarted((held) => [...held.filter((item) => item.video.prdbId !== video.prdbId), { video, index }]
        .sort((a, b) => a.index - b.index))
    },
  }), [filtered, mark])

  return (
    <StartedDownload value={downloads}>
      <div ref={grid}>
        <ListResults query={query} display={display} loading={<CardGridLoading />} of={of} empty={empty}>
          {(cards) => (
            <Grid
              activity={states}
              includeSite={includeSite}
              onOpen={openPreview}
              returnTo={returnTo}
              videos={cards}
            />
          )}
        </ListResults>
      </div>
      <PreviewOverlay activity={open ? states.get(open) : undefined} returnTo={returnTo} videos={display.items} />
    </StartedDownload>
  )
}
