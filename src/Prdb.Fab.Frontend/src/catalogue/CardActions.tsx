import { useContext, useEffect, useId, useLayoutEffect, useRef, useState, type ReactNode } from 'react'
import { useIsMutating, useMutation, useQueryClient } from '@tanstack/react-query'
import { Link } from 'react-router'

import { downloadBest, setWanted, type VideoCard } from '../api/client.ts'
import { videoReleasePath } from '../release/routes.ts'
import { recorded, useDownloadFeedback } from '../download/DownloadFeedback.tsx'
import { withReturn } from '../ui/navigation.tsx'
import { Icon } from '../ui/Icon.tsx'
import { activityKey, cacheDownload, StartedDownload } from './activity.ts'
import { IgnoreSiteDialog } from './IgnoreSite.tsx'
import { PreferenceProblem } from './PreferenceButton.tsx'
import { prdbVideoUrl } from './prdb.ts'
import styles from './CardActions.module.css'
import { usePreference } from './toggle.ts'

/**
 * What a person can do with a Video, the same on every surface that shows one:
 * one act or destination, and a menu for everything less frequent.
 *
 * Only a Download is drawn as the thing to press. It is the one act here that
 * starts something; everything else leads somewhere, and a page of cards on
 * which every button shouts says nothing about which of them can be downloaded.
 */
export function CardActions({
  video,
  returnTo,
  includeSite = false,
  wantedInRow = false,
}: {
  video: VideoCard
  returnTo: string
  includeSite?: boolean
  /** A card marks Wanted on its picture. A Preview has none to put it on. */
  wantedInRow?: boolean
}) {
  const cache = useQueryClient()
  const { notify } = useDownloadFeedback()
  const { keepCard, remember } = useContext(StartedDownload)
  const mutationKey = ['download-best', video.prdbId]
  const starting = useIsMutating({ mutationKey }) > 0
  const [ignoring, setIgnoring] = useState(false)
  const download = useMutation({
    mutationKey,
    mutationFn: () => downloadBest(video.prdbId),
    onSuccess: (answer) => {
      const { outcome, downloadId } = answer
      if (recorded(outcome)) notify({ id: downloadId, title: video.title, outcome, from: returnTo })
      if (recorded(outcome) || outcome === 'AlreadyDownloading') {
        remember({ ...video, ...cacheDownload(cache, video.prdbId, answer) })
      }
    },
    onSettled: async (answer) => {
      // Only a filter which loses this row must rebuild its offsets. The
      // visible cards get their current badges and Wanted marks in one read.
      const refresh = keepCard || !answer || (!recorded(answer.outcome) && answer.outcome !== 'AlreadyDownloading')
      await Promise.all([
        cache.invalidateQueries({ queryKey: activityKey }),
        cache.invalidateQueries({ queryKey: ['dashboard'] }),
        refresh
          ? cache.invalidateQueries({ queryKey: ['catalogue'] })
          : cache.invalidateQueries({ queryKey: ['catalogue'], type: 'inactive', refetchType: 'none' }),
        cache.invalidateQueries({ queryKey: ['downloads'] }),
        cache.invalidateQueries({ queryKey: ['releases'] }),
      ])
    },
  })
  const verdict = download.data
  const refused = verdict && !recorded(verdict.outcome) && verdict.outcome !== 'AlreadyDownloading'
  const problem = download.error?.message ?? (refused ? verdict.detail : null)
  const releases = videoReleasePath(video.prdbId, returnTo)
  const held = Boolean(video.heldQualities?.length)
  const canDownload = video.downloadReady && !video.activeDownloadId && !held
  const destination = destinationOf(video, releases, returnTo)

  return (
    <div className={styles.control}>
      <div className={styles.actions}>
        {canDownload ? (
          <button
            aria-busy={starting}
            aria-label={`Download the preferred available Quality of ${video.title}`}
            className={`${styles.primary} ${styles.download}`}
            disabled={starting}
            onClick={() => download.mutate()}
            type="button"
          >
            <Icon name="download" />
            <span>{starting ? 'Starting…' : 'Download'}</span>
          </button>
        ) : (
          <Link aria-label={`${destination.label}: ${video.title}`} className={styles.primary} to={destination.to}>
            <Icon name={video.activeDownloadId ? 'download' : held ? 'library' : 'search'} />
            <span>{destination.label}</span>
          </Link>
        )}
        {wantedInRow && !video.siteIgnored && <WantedButton video={video} />}
        <MoreMenu title={video.title}>
          {/* Where the button beside it does not already lead there. */}
          {(canDownload || destination.to !== releases) && (
            <Link to={releases}>
              <Icon name="search" />
              <span>{held ? 'Find another Release' : 'View Releases'}</span>
            </Link>
          )}
          {includeSite && video.sitePrdbId && (
            <Link to={withReturn(`/sites/${video.sitePrdbId}`, returnTo)}>
              <Icon name="site" />
              <span>{video.site ?? 'View Site'}</span>
            </Link>
          )}
          <a href={prdbVideoUrl(String(video.prdbId))} rel="noreferrer" target="_blank">
            <Icon name="external" />
            <span>Open in prdb</span>
          </a>
          {includeSite && video.sitePrdbId && !video.siteIgnored && (
            <button onClick={() => setIgnoring(true)} type="button">
              <Icon name="ignored" />
              <span>Ignore {video.site ?? 'this Site'}…</span>
            </button>
          )}
        </MoreMenu>
      </div>

      {ignoring && video.sitePrdbId && (
        <IgnoreSiteDialog
          onClose={() => setIgnoring(false)}
          site={{ prdbId: video.sitePrdbId, title: video.site ?? 'this Site' }}
        />
      )}

      {problem && canDownload && (
        <span className={styles.error} role="alert">
          {problem}{' '}
          {verdict?.outcome !== 'AlreadyHeld' && <button disabled={starting} onClick={() => download.mutate()} type="button">Retry</button>}
        </span>
      )}
    </div>
  )
}

/** Where a Video that cannot be downloaded from its card leads instead. */
function destinationOf(video: VideoCard, releases: string, from: string): { label: string; to: string } {
  if (video.activeDownloadId) return { label: 'View Download', to: withReturn(`/downloads/${video.activeDownloadId}`, from) }
  if (video.heldQualities?.length) return { label: 'View Library', to: withReturn(`/library/${video.prdbId}`, from) }
  if (video.availability === 'NoIdentifiedRelease') return { label: 'Find Release', to: releases }

  // There are Releases, and none of them is one to start without looking.
  return { label: 'Check Releases', to: releases }
}

function WantedButton({ video }: { video: VideoCard }) {
  const wanted = usePreference(video.wanted, (desired) => setWanted(video.prdbId, desired))

  return (
    <>
      <button
        aria-busy={wanted.pending}
        aria-pressed={video.wanted}
        className={styles.wanted}
        disabled={wanted.pending}
        onClick={wanted.toggle}
        type="button"
      >
        <Icon active={video.wanted} name="wanted" />
        <span>Wanted</span>
      </button>
      <PreferenceProblem preference={wanted} />
    </>
  )
}

/** The overflow of a card, whichever card it is. Choosing something closes it. */
export function MoreMenu({
  title,
  children,
}: {
  title: string
  children: ReactNode
}) {
  const [open, setOpen] = useState(false)
  const menuId = useId()
  const container = useRef<HTMLDivElement>(null)
  const trigger = useRef<HTMLButtonElement>(null)
  const menu = useRef<HTMLDivElement>(null)

  useLayoutEffect(() => {
    const anchor = trigger.current
    const panel = menu.current
    if (!open || !anchor || !panel) return
    const modal = anchor.closest('[aria-modal="true"]')
    const topBar = !modal && document.querySelector('[data-nav-top]')
    const bottomBar = !modal && document.querySelector('[data-nav-bottom]')
    const position = () => {
      const rect = anchor.getBoundingClientRect()
      const gap = 8
      const top = (topBar ? topBar.getBoundingClientRect().height : 0) + gap
      const bottom = window.innerHeight - (bottomBar ? bottomBar.getBoundingClientRect().height : 0) - gap
      if (rect.bottom < top || rect.top > bottom) {
        setOpen(false)
        return
      }
      const below = bottom - rect.bottom - gap
      const above = rect.top - top - gap
      const up = below < panel.scrollHeight + 2 && above > below
      panel.style.maxHeight = `${Math.max(0, up ? above : below)}px`
      const left = Math.max(gap, Math.min(rect.right - panel.offsetWidth, window.innerWidth - panel.offsetWidth - gap))
      panel.style.left = `${left}px`
      panel.style.top = `${up ? rect.top - gap - panel.offsetHeight : rect.bottom + gap}px`
    }
    position()
    const observer = new ResizeObserver(position)
    observer.observe(anchor)
    observer.observe(panel)
    window.addEventListener('resize', position)
    window.addEventListener('scroll', position, true)
    return () => {
      observer.disconnect()
      window.removeEventListener('resize', position)
      window.removeEventListener('scroll', position, true)
    }
  }, [open])

  useEffect(() => {
    if (!open) return

    const closeOutside = (event: PointerEvent) => {
      if (event.target instanceof Node && !container.current?.contains(event.target)) setOpen(false)
    }
    document.addEventListener('pointerdown', closeOutside)
    return () => document.removeEventListener('pointerdown', closeOutside)
  }, [open])

  return (
    <div
      className={styles.more}
      onBlur={(event) => {
        if (event.relatedTarget instanceof Node && !event.currentTarget.contains(event.relatedTarget)) setOpen(false)
      }}
      onKeyDown={(event) => {
        if (open && event.key === 'Escape') {
          event.stopPropagation()
          setOpen(false)
          trigger.current?.focus()
        }
      }}
      ref={container}
    >
      <button
        aria-controls={open ? menuId : undefined}
        aria-expanded={open}
        aria-label={`More actions for ${title}`}
        className={styles.iconButton}
        onClick={(event) => {
          // A pointer click need not focus a button in WebKit. Keep Escape
          // and the next Tab inside this disclosure when it opens.
          event.currentTarget.focus({ preventScroll: true })
          setOpen(!open)
        }}
        ref={trigger}
        title="More actions"
        type="button"
      >
        <Icon name="more" />
      </button>
      {open && (
        <div
          className={styles.menu}
          ref={menu}
          id={menuId}
          onClick={(event) => {
            if (event.target instanceof Element && event.target.closest('a, button')) setOpen(false)
          }}
        >
          {children}
        </div>
      )}
    </div>
  )
}
