import { useEffect, useId, useRef, useState, type ReactNode } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Link } from 'react-router'

import { downloadBest, setWanted, type VideoCard } from '../api/client.ts'
import { videoReleasePath } from '../release/routes.ts'
import { Icon } from '../ui/Icon.tsx'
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
  menuAbove = false,
  wantedInRow = false,
}: {
  video: VideoCard
  returnTo: string
  includeSite?: boolean
  menuAbove?: boolean
  /** A card marks Wanted on its picture. A Preview has none to put it on. */
  wantedInRow?: boolean
}) {
  const cache = useQueryClient()
  const [ignoring, setIgnoring] = useState(false)
  const download = useMutation({
    mutationFn: () => downloadBest(video.prdbId),
    onSuccess: async () => {
      await Promise.all([
        cache.invalidateQueries({ queryKey: ['catalogue'] }),
        cache.invalidateQueries({ queryKey: ['downloads'] }),
        cache.invalidateQueries({ queryKey: ['releases'] }),
      ])
    },
  })
  const verdict = download.data
  const refused = verdict && !['Submitted', 'Pending', 'SubmissionUnknown'].includes(verdict.outcome)
  const problem = download.error?.message ?? (refused ? verdict.detail : null)
  const releases = videoReleasePath(video.prdbId, returnTo)
  const held = Boolean(video.heldQualities?.length)
  const canDownload = video.downloadReady && !video.activeDownloadId && !held
  const destination = destinationOf(video, releases)

  return (
    <div className={styles.control}>
      <div className={styles.actions}>
        {canDownload ? (
          <button
            aria-busy={download.isPending}
            aria-label={`Download the preferred available Quality of ${video.title}`}
            className={`${styles.primary} ${styles.download}`}
            disabled={download.isPending}
            onClick={() => download.mutate()}
            type="button"
          >
            <Icon name="download" />
            <span>{download.isPending ? 'Starting…' : 'Download'}</span>
          </button>
        ) : (
          <Link aria-label={`${destination.label}: ${video.title}`} className={styles.primary} to={destination.to}>
            <span>{destination.label}</span>
          </Link>
        )}
        {wantedInRow && !video.siteIgnored && <WantedButton video={video} />}
        <MoreMenu above={menuAbove} title={video.title}>
          {/* Where the button beside it does not already lead there. */}
          {(canDownload || destination.to !== releases) && (
            <Link to={releases}>
              <Icon name="search" />
              <span>{held ? 'Find another Release' : 'View Releases'}</span>
            </Link>
          )}
          {includeSite && video.sitePrdbId && (
            <Link to={`/sites/${video.sitePrdbId}`}>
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

      {problem && (
        <span className={styles.error} role="alert">
          {problem}{' '}
          <button disabled={download.isPending} onClick={() => download.mutate()} type="button">Retry</button>
        </span>
      )}
    </div>
  )
}

/** Where a Video that cannot be downloaded from its card leads instead. */
function destinationOf(video: VideoCard, releases: string): { label: string; to: string } {
  if (video.activeDownloadId) return { label: 'View Download', to: `/downloads/${video.activeDownloadId}` }
  if (video.heldQualities?.length) return { label: 'View Library', to: `/library/${video.prdbId}` }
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
  above = false,
  children,
}: {
  title: string
  above?: boolean
  children: ReactNode
}) {
  const [open, setOpen] = useState(false)
  const menuId = useId()
  const container = useRef<HTMLDivElement>(null)
  const trigger = useRef<HTMLButtonElement>(null)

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
        onClick={() => setOpen(!open)}
        ref={trigger}
        title="More actions"
        type="button"
      >
        <Icon name="more" />
      </button>
      {open && (
        <div
          className={`${styles.menu} ${above ? styles.menuAbove : ''}`}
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
