import { memo, useEffect, useRef, useState, type ReactNode } from 'react'
import { withReturn } from '../ui/navigation.tsx'
import { Link, useLocation } from 'react-router'

import { setWanted, type LibraryPage, type VideoActivity, type VideoCard } from '../api/client.ts'
import { Icon } from '../ui/Icon.tsx'
import list from '../ui/List.module.css'
import { relativeDate, relativeTime } from '../ui/relativeDate.ts'
import { downloadLabel, useGridActivity, type DownloadStatus } from './activity.ts'
import { CardActions } from './CardActions.tsx'
import { DownloadProblemLink } from './DownloadProblemLink.tsx'
import styles from './Grid.module.css'
import { PreferenceMark, PreferenceProblem } from './PreferenceButton.tsx'
import { usePreference } from './toggle.ts'
import { actorPath } from './videoChoices.ts'

type LibraryCard = LibraryPage['entries'][number]

/**
 * The grid, written once and used by every browse surface.
 *
 * ADR 0012 makes the browse surfaces artwork grids that differ in their source
 * and never in the card, and ADR 0068 settles what the card says and does. So
 * a surface hands over Videos and where to come back to, and nothing else about
 * a card is its to choose.
 */
export function Grid({
  activity,
  videos,
  returnTo,
  includeSite = false,
  onOpen,
}: {
  activity: ReadonlyMap<string, VideoActivity>
  videos: readonly VideoCard[]
  returnTo: string
  /** Whether the way to the Video's Site is worth offering, which on the Site's own page it is not. */
  includeSite?: boolean
  /**
   * What a click on the card does. ADR 0060 makes that a Preview over this
   * grid, which is why it is a callback rather than a destination: nothing is
   * navigated to, and the list stays where it was.
   */
  onOpen: (prdbId: string) => void
}) {
  return (
    <CardGrid>
      {videos.map((video) => (
        <CatalogueCard
          activity={activity.get(video.prdbId)}
          includeSite={includeSite}
          key={video.prdbId}
          onOpen={onOpen}
          returnTo={returnTo}
          video={video}
        />
      ))}
    </CardGrid>
  )
}

/** The held-only sibling of the Catalogue grids, using the same card. */
export function LibraryGrid({
  entries,
  menu,
}: {
  entries: readonly LibraryCard[]
  menu: (entry: LibraryCard) => ReactNode
}) {
  const location = useLocation()
  const { grid, states } = useGridActivity(entries)
  return (
    <div ref={grid}>
      <CardGrid>
        {entries.map((entry) => (
          <Card
            artwork={<Artwork fallbackLabel={entry.site ?? undefined} title={entry.title} videoId={entry.artworkId} />}
            key={entry.id}
            menu={menu(entry)}
            meta={<VideoMetadata video={entry} from={location.pathname + location.search} />}
            note={entry.catalogueNotice}
            prdbId={entry.id}
            problem={<DownloadProblemLink problem={(states.get(entry.id) ?? entry).downloadProblem} returnTo={location.pathname + location.search} title={entry.title} />}
            runtime={describeRuntime(entry.runtimeSeconds)}
            status={statusOf({ ...(states.get(entry.id) ?? { ...entry, heldQualities: entry.qualities }), bestAvailableQuality: null }, true)}
            title={entry.title}
            to={withReturn(`/library/${entry.id}`, location.pathname + location.search)}
          />
        ))}
      </CardGrid>
    </div>
  )
}

/** The columns. Pictures of people are upright, so more of them fit in a row. */
export function CardGrid({ portraits = false, children }: { portraits?: boolean; children: ReactNode }) {
  return <ul className={`${styles.grid} ${portraits ? styles.portraits : ''}`}>{children}</ul>
}

/** The shape of a page of cards, while its first answer is being read. */
export function CardGridLoading({ portraits = false }: { portraits?: boolean }) {
  return (
    <div aria-hidden="true">
      <CardGrid portraits={portraits}>
        {Array.from({ length: 12 }, (_, index) => (
          <li className={styles.card} key={index}>
            <span className={styles.frame} />
            <span className={styles.lineLoading} />
            <span className={styles.lineLoading} />
          </li>
        ))}
      </CardGrid>
    </div>
  )
}

// Appending a batch or refreshing visible badges should leave the hundreds
// of unchanged cards above them alone.
const CatalogueCard = memo(function CatalogueCard({
  video: original,
  activity,
  returnTo,
  includeSite,
  onOpen,
}: {
  activity?: VideoActivity
  video: VideoCard
  returnTo: string
  includeSite: boolean
  onOpen: (prdbId: string) => void
}) {
  const video = activity ? { ...original, ...activity } : original
  const wanted = usePreference(video.wanted, (desired) => setWanted(video.prdbId, desired))

  return (
    <Card
      actions={<CardActions includeSite={includeSite} returnTo={returnTo} video={video} />}
      artwork={<Artwork fallbackLabel={video.site ?? undefined} title={video.title} videoId={video.id} />}
      /* prdb refuses a Wanted Video of an ignored Site, so there is no mark to set. */
      mark={!video.siteIgnored && (
        <PreferenceMark icon="wanted" label={video.wanted ? 'Remove from Wanted' : 'Mark Wanted'} preference={wanted} />
      )}
      meta={<VideoMetadata video={video} from={returnTo} />}
      note={noteOf(video)}
      onOpen={() => onOpen(video.prdbId)}
      prdbId={video.prdbId}
      problem={<>
        <DownloadProblemLink problem={video.downloadProblem} returnTo={returnTo} title={video.title} />
        <PreferenceProblem preference={wanted} />
      </>}
      runtime={describeRuntime(video.durationMs == null ? null : Number(video.durationMs) / 1000)}
      status={statusOf(video)}
      title={video.title}
    />
  )
})

/**
 * One card: a picture with at most three things on it, a title, its credits, and
 * what can be done.
 *
 * It has a destination or a way to open in place, never both — two answers to
 * one click is worse than none. A Library Entry, a Site and an Actor have a
 * page of their own; a Catalogue Video takes the Preview (ADR 0060).
 */
export function Card({
  artwork,
  title,
  meta,
  note,
  status,
  runtime,
  mark,
  problem,
  menu,
  actions,
  to,
  onOpen,
  prdbId,
}: {
  artwork: ReactNode
  title: string
  meta: ReactNode
  /** Something about this one that a person may have to act on. */
  note?: ReactNode
  status?: ReactNode
  runtime?: string | null
  /** The yes-or-no kept in the prdb account, on the picture. */
  mark?: ReactNode
  /** A problem and a way to resolve it, independent of the picture. */
  problem?: ReactNode
  /** Beside the title, for a card with no row of actions. */
  menu?: ReactNode
  actions?: ReactNode
  to?: string
  onOpen?: () => void
  /** Named on the opener so the Preview can scroll the grid to this card. */
  prdbId?: string
}) {
  return (
    <li className={styles.card}>
      <div className={styles.visual}>
        {to
          ? <Link aria-hidden="true" className={styles.opener} data-video={prdbId} tabIndex={-1} to={to}>{artwork}</Link>
          : <button
              aria-label={`Preview ${title}`}
              className={styles.opener}
              data-video={prdbId}
              onClick={onOpen}
              type="button"
            >
              {artwork}
            </button>}
        {mark}
        {(status || runtime) && (
          <div className={styles.facts}>
            {status}
            {runtime && <span className={styles.runtime}>{runtime}</span>}
          </div>
        )}
      </div>
      <div className={styles.text}>
        <div className={styles.words}>
          {to
            ? <Link className={styles.title} title={title} to={to}><span>{title}</span></Link>
            : <button className={styles.title} onClick={onOpen} tabIndex={-1} title={title} type="button"><span>{title}</span></button>}
          <div className={styles.meta}>{meta}</div>
          {note && <div className={styles.note}>{note}</div>}
          {problem}
        </div>
        {menu}
      </div>
      {actions && <div className={styles.cardActions}>{actions}</div>}
    </li>
  )
}

/** The title still opens the Video. Each credit has its own destination. */
export function VideoMetadata({ video, from }: {
  video: Pick<LibraryCard, 'site' | 'sitePrdbId' | 'platform' | 'actors'> & Partial<Pick<VideoCard, 'releaseDate' | 'createdAtUtc'>>
  from: string
}) {
  const [expanded, setExpanded] = useState(false)
  const [path, query] = from.split('?')
  const parameters = new URLSearchParams(query)
  const added = video.createdAtUtc && (
    (path === '/' && parameters.get('order') !== 'latest') ||
    parameters.get('sort') === 'CreatedDescending' || parameters.get('date') === 'Added'
  ) ? video.createdAtUtc : null
  const { site, sitePrdbId, platform, releaseDate } = video
  const actors = video.actors ?? []
  const siteLabel = [site, platform].filter(Boolean).join(' · ')
  return (
    <div className={styles.metadata}>
      <div className={styles.byline}>
        {site && (sitePrdbId && path !== `/sites/${sitePrdbId}`
          ? <Link className={styles.site} title={siteLabel} to={withReturn(`/sites/${sitePrdbId}`, from)}>{site}</Link>
          : <span className={styles.site} title={siteLabel}>{site}</span>)}
        {site && platform && !site.toLowerCase().includes(platform.toLowerCase()) && (
          <span className={styles.platform} title={platform}>{platform}</span>
        )}
        {added
          ? <time dateTime={added} title={`Added to prdb ${new Date(added).toLocaleString()}`}>{relativeTime(added)}</time>
          : releaseDate && <time dateTime={releaseDate} title={`Released ${releaseDate}`}>{relativeDate(releaseDate)}</time>}
      </div>
      {actors.length > 0 && (
        <div className={expanded ? styles.expanded : styles.credits}>
          {actors.slice(0, expanded ? undefined : 2).map((actor) => (
            path === `/actors/${actor.prdbId}`
              ? <span title={actor.name} key={actor.prdbId}>{actor.name}</span>
              : <Link title={actor.name} key={actor.prdbId} to={actorPath(actor.prdbId, from)}>{actor.name}</Link>
          ))}
          {actors.length > 1 && (
            <button
              aria-expanded={expanded}
              className={!expanded && actors.length === 2 ? styles.narrow : undefined}
              onClick={() => setExpanded(!expanded)}
              type="button"
            >
              {expanded ? <>Less<span className={list.srOnly}> · Collapse Actors</span></> : <>
                <span className={styles.wide}>+{actors.length - 2}</span>
                <span className={styles.narrow}>+{actors.length - 1}</span>
                <span className={list.srOnly}> · Show all {actors.length} Actors</span>
              </>}
            </button>
          )}
        </div>
      )}
    </div>
  )
}

/**
 * ADR 0030: the grid asks the tool for a picture by video, never the CDN. What
 * comes back is a cached file, one fetched on sight, or an empty answer — and
 * the third is not an error to report. It is a video prdb publishes no image
 * for, one whose URL has died, or a slow CDN. For the first two a picture a
 * prdb user made may stand in (ADR 0075); otherwise the frame stays empty.
 */
export function Artwork({
  videoId,
  title,
  fallbackLabel,
  frameClassName = styles.frame,
  imageClassName = styles.image,
  absentClassName = styles.absent,
}: {
  videoId: VideoCard['id']
  title: string
  fallbackLabel?: string
  frameClassName?: string
  imageClassName?: string
  absentClassName?: string
}) {
  return (
    <CachedArtwork
      path={`/api/artwork/${videoId}`}
      standInPath={`/api/artwork/${videoId}/stand-in`}
      title={title}
      fallbackLabel={fallbackLabel}
      frameClassName={frameClassName}
      imageClassName={imageClassName}
      absentClassName={absentClassName}
    />
  )
}

export function CachedArtwork(props: {
  path: string
  /** Asked only where `path` has no picture. */
  standInPath?: string
  title: string
  fallbackLabel?: string
  frameClassName?: string
  imageClassName?: string
  absentClassName?: string
}) {
  return <ArtworkResource key={props.path} {...props} />
}

function ArtworkResource({
  path,
  standInPath,
  title,
  fallbackLabel,
  frameClassName = styles.frame,
  imageClassName = styles.image,
  absentClassName = styles.absent,
}: {
  path: string
  standInPath?: string
  title: string
  fallbackLabel?: string
  frameClassName?: string
  imageClassName?: string
  absentClassName?: string
}) {
  const frame = useRef<HTMLSpanElement>(null)
  const [source, setSource] = useState<string | null>(null)
  const [absent, setAbsent] = useState(false)

  useEffect(() => {
    const controller = new AbortController()
    let objectUrl: string | null = null

    const load = async () => {
      try {
        let answer = await fetch(path, { signal: controller.signal })
        if (answer.status === 204 && standInPath) {
          answer = await fetch(standInPath, { signal: controller.signal })
        }
        if (answer.status === 204 || !answer.ok) {
          if (!controller.signal.aborted) setAbsent(true)
          return
        }

        const blob = await answer.blob()
        if (controller.signal.aborted) return
        objectUrl = URL.createObjectURL(blob)
        setSource(objectUrl)
      } catch (error) {
        if (!(error instanceof DOMException && error.name === 'AbortError')) setAbsent(true)
      }
    }

    const target = frame.current
    if (!target || !('IntersectionObserver' in window)) {
      void load()
      return () => {
        controller.abort()
        if (objectUrl) URL.revokeObjectURL(objectUrl)
      }
    }

    const observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((entry) => entry.isIntersecting)) {
          observer.disconnect()
          void load()
        }
      },
      { rootMargin: '240px' },
    )
    observer.observe(target)

    return () => {
      observer.disconnect()
      controller.abort()
      if (objectUrl) URL.revokeObjectURL(objectUrl)
    }
  }, [path, standInPath])

  return (
    <span className={frameClassName} ref={frame}>
      {absent ? (
        <ArtworkFallback className={absentClassName} label={fallbackLabel} title={title} />
      ) : source ? (
        <img
          className={`${imageClassName} ${styles.arriving}`}
          src={source}
          alt={title}
          onError={() => setAbsent(true)}
        />
      ) : null /* The empty box is the placeholder: a page of spinners is a page of movement. */}
    </span>
  )
}

/** What stands in for a picture there is none of. */
export function ArtworkFallback({ title, label, className = styles.absent }: { title: string; label?: string; className?: string }) {
  return (
    <span
      aria-label={`No artwork available for ${title}`}
      className={`${className} ${styles.fallback}`}
      data-initials={(label ?? title).trim().slice(0, 2).toUpperCase()}
      role="img"
    />
  )
}

/**
 * A second Quality may be on its way while the first is already held. What could
 * be downloaded shares its corner with what is being downloaded, and gives way.
 */
function statusOf(video: DownloadStatus & Pick<VideoCard, 'heldQualities' | 'bestAvailableQuality'>, library = false): ReactNode {
  const held = video.heldQualities ?? []
  const download = downloadLabel(video)
  const offer = download ? null : video.bestAvailableQuality
  if (!download && !held.length && !offer) return null

  return (
    <>
      {held.length > 0 && (
        <span className={styles.held} title={`In Library: ${held.join(', ')}`}>
          <Icon name="check" />
          {!library && <span className={styles.heldLabel}>In Library</span>}
          <span className={styles.quality}>{shortQualities(held)}</span>
        </span>
      )}
      {offer && (
        <span className={styles.offer}>
          <Icon name="download" />
          <span className={list.srOnly}>Best available Quality, from Release names: {offer}, </span>
          {step(offer)}
        </span>
      )}
      {download && (
        <span className={styles.downloading} data-unknown={video.activeSubmissionState === 'Unknown'}>
          <Icon name="download" />
          {video.downloadPercent == null ? download : <>
            <span className={styles.downloadName}>Downloading </span>
            <span>{video.downloadPercent}%</span>
          </>}
        </span>
      )}
      {download && video.downloadPercent != null && (
        <span aria-hidden="true" className={styles.progress}>
          <span style={{ width: `${video.downloadPercent}%` }} />
        </span>
      )}
    </>
  )
}

/**
 * A write to prdb that is still being repeated is not a problem anybody has to
 * solve, whatever its last attempt said. One that was refused is.
 */
function noteOf(video: VideoCard): ReactNode {
  if (video.wantedSyncPending) {
    return <span title={video.wantedSyncFailure ?? undefined}>Wanted not synced yet, retrying</span>
  }
  if (video.wantedSyncFailure) return `Wanted sync blocked: ${video.wantedSyncFailure}`
  return video.catalogueNotice
}

/** The best Quality held, and how many others there are. */
function shortQualities(qualities: readonly string[]): string {
  const [best, ...others] = [...qualities].sort((one, other) => lines(other) - lines(one))
  return others.length > 0 ? `${best} +${others.length}` : best ?? ''
}

/** The three steps a card tells apart (ADR 0077). Releases has the exact Quality. */
function step(quality: string): string {
  return lines(quality) >= 2160 ? 'UHD' : lines(quality) >= 720 ? 'HD' : 'SD'
}

function lines(quality: string): number {
  return Number.parseInt(quality, 10) || 0
}

function describeRuntime(seconds: number | string | null | undefined): string | null {
  if (seconds == null) return null
  const minutes = Math.max(1, Math.round(Number(seconds) / 60))
  return minutes >= 60 ? `${Math.floor(minutes / 60)}h ${minutes % 60}m` : `${minutes} min`
}
