import type { ReactNode } from 'react'
import { Link, useLocation } from 'react-router'

import type { AccountPreferenceVerdict, VideoPage } from '../api/client.ts'
import { Icon } from '../ui/Icon.tsx'
import list from '../ui/List.module.css'
import { ListPage } from '../ui/ListPage.tsx'
import { SearchField } from '../ui/SearchField.tsx'
import { ArtworkFallback, CachedArtwork, Card, Grid } from './Grid.tsx'
import gridStyles from './Grid.module.css'
import { PreferenceMark, PreferenceProblem } from './PreferenceButton.tsx'
import { PreviewOverlay } from './Preview.tsx'
import { usePreview } from './preview.ts'
import styles from './ContextBrowse.module.css'
import { usePreference } from './toggle.ts'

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

/** The frame of one Site's or one Actor's Videos. */
export function ContextPage({
  title,
  back,
  busy,
  total,
  releasesTo,
  favourite,
  detail,
  search,
  setSearch,
  children,
}: {
  title: string
  back: { to: string; label: string }
  busy: boolean
  total: number
  releasesTo: string
  favourite: ReactNode
  detail?: ReactNode
  search: string
  setSearch: (search: string) => void
  children: ReactNode
}) {
  return (
    <>
      <Link className={styles.back} to={back.to}>← {back.label}</Link>
      <ListPage
        aside={<>{favourite}<Link className={styles.releasesLink} to={releasesTo}>View Releases</Link></>}
        busy={busy}
        count={`${total.toLocaleString('en')} ${total === 1 ? 'video' : 'videos'}`}
        title={title}
      >
        {detail}
        <div className={list.controls}>
          <SearchField apply={setSearch} label={`Search videos of ${title}`} placeholder="Search video titles…" value={search} />
        </div>
        {children}
      </ListPage>
    </>
  )
}

/** A page of Videos, each opening a Preview over the list it is in. */
export function VideoGrid({ page, includeSite }: { page: VideoPage; includeSite?: boolean }) {
  const location = useLocation()
  const { openPreview } = usePreview()

  return (
    <Grid
      includeSite={includeSite}
      onOpen={(video) => openPreview(video.prdbId)}
      returnTo={location.pathname + location.search}
      videos={page.videos}
    />
  )
}

/**
 * The Preview itself, beside the results rather than among them. A Download
 * started from it may take the last card off the list, and the sheet a person
 * is reading must not go with it.
 */
export function VideoPreview({ page }: { page?: VideoPage }) {
  const location = useLocation()

  return <PreviewOverlay returnTo={location.pathname + location.search} videos={page?.videos ?? []} />
}
