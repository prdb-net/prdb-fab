import type { ReactNode } from 'react'
import { useEffect, useRef, useState, useSyncExternalStore } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link, useLocation } from 'react-router'

import { readAccessState, readNavigationCounts } from '../api/client.ts'
import { accessStateKey } from '../access/state.ts'
import { SettingsRail } from '../settings/SettingsRail.tsx'
import { DownloadFeedback } from '../download/DownloadFeedback.tsx'
import { PageScroll, returnPage, ReturnLink } from '../ui/navigation.tsx'
import { BrandLogo } from '../ui/BrandLogo.tsx'
import { useSfwMode } from './useSfwMode.ts'
import styles from './Chrome.module.css'

type IconName =
  | 'actors'
  | 'dashboard'
  | 'download'
  | 'library'
  | 'log'
  | 'more'
  | 'new'
  | 'review'
  | 'search'
  | 'settings'
  | 'status'
  | 'sites'
  | 'wanted'

type Destination = {
  label: string
  shortLabel?: string
  show?: 'both' | 'desktop' | 'footer'
  to: string
  icon: IconName
}

const destinations: Destination[] = [
  { label: 'What’s new', shortLabel: 'New', to: '/', icon: 'new', show: 'both' },
  { label: 'Search', to: '/search', icon: 'search', show: 'both' },
  { label: 'Sites', to: '/sites', icon: 'sites' },
  { label: 'Actors', to: '/actors', icon: 'actors' },
  { label: 'Wanted', to: '/wanted', icon: 'wanted', show: 'desktop' },
  { label: 'Dashboard', to: '/dashboard', icon: 'dashboard', show: 'desktop' },
  { label: 'Downloads', to: '/downloads', icon: 'download', show: 'both' },
  { label: 'Library', to: '/library', icon: 'library', show: 'both' },
  { label: 'Review queue', shortLabel: 'Review', to: '/review-queue', icon: 'review', show: 'desktop' },
  { label: 'Operation log', to: '/operation-log', icon: 'log' },
  { label: 'Status', to: '/status', icon: 'status' },
  { label: 'Settings', to: '/settings', icon: 'settings', show: 'footer' },
]

const smallWindow = window.matchMedia('(width < 40rem)')
const smallSettings = window.matchMedia('(max-width: 52rem)')
function watchWidth(changed: () => void) {
  smallWindow.addEventListener('change', changed)
  smallSettings.addEventListener('change', changed)
  return () => {
    smallWindow.removeEventListener('change', changed)
    smallSettings.removeEventListener('change', changed)
  }
}

/**
 * The way between the application's two bodies of work: discovering what to
 * fetch, and following what becomes of it. Releases remain contextual to a
 * Video rather than becoming a tenth top-level destination.
 *
 * The shell appears only once setup is complete. During onboarding the wizard
 * remains the whole page, as settled by ADR 0010.
 */
export function Chrome({ children }: { children: ReactNode }) {
  const sfw = useSfwMode()
  const state = useQuery({ queryKey: accessStateKey, queryFn: readAccessState })
  const counts = useQuery({
    queryKey: ['dashboard', 'counts'],
    queryFn: readNavigationCounts,
    enabled: state.data?.nextStep === 'Complete',
    // Files arrive for review while nobody is on the Review queue, and the
    // badge is what says so. Nothing in the browser knows when to ask again.
    refetchInterval: 10000,
    refetchOnWindowFocus: true,
  })
  const location = useLocation()
  const inSettings = location.pathname === '/settings' || location.pathname.startsWith('/settings/')
  const mobile = useSyncExternalStore(watchWidth, () => (inSettings ? smallSettings : smallWindow).matches)
  const lastApplicationLocation = useRef('/')
  const carriedFrom = new URLSearchParams(location.search).get('from')
  const returnTo = returnPage(carriedFrom)?.to ?? lastApplicationLocation.current

  useEffect(() => {
    lastApplicationLocation.current = inSettings ? returnTo : location.pathname + location.search + location.hash
  }, [inSettings, returnTo, location.pathname, location.search, location.hash])

  const contextDestination = releaseContextDestination(location.pathname, location.search)
  const [moreOpen, setMoreOpen] = useState(false)
  const closeButton = useRef<HTMLButtonElement>(null)
  const moreButton = useRef<HTMLButtonElement>(null)
  const sheet = useRef<HTMLDivElement>(null)
  const reviewCount = Number(counts.data?.waitingForReview ?? 0)
  const downloading = Number(counts.data?.outstanding ?? 0)

  useEffect(() => setMoreOpen(false), [location.key, mobile])

  useEffect(() => {
    if (!moreOpen) return

    const previousOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    closeButton.current?.focus()

    const closeOnEscape = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        setMoreOpen(false)
        moreButton.current?.focus()
      }

      if (event.key !== 'Tab') return

      const focusable = sheet.current?.querySelectorAll<HTMLElement>('a[href], button:not([disabled])')
      const first = focusable?.item(0)
      const last = focusable?.item((focusable?.length ?? 1) - 1)

      if (event.shiftKey && document.activeElement === first) {
        event.preventDefault()
        last?.focus()
      } else if (!event.shiftKey && document.activeElement === last) {
        event.preventDefault()
        first?.focus()
      }
    }

    window.addEventListener('keydown', closeOnEscape)
    return () => {
      document.body.style.overflow = previousOverflow
      window.removeEventListener('keydown', closeOnEscape)
    }
  }, [moreOpen])

  if (state.data?.nextStep !== 'Complete') {
    return children
  }

  const visible = destinations.filter(({ show }) => show === 'both' || (!mobile && show === 'desktop'))
  const extra = destinations.filter(({ show }) => mobile ? show !== 'both' : !show)
  const current = contextDestination ?? location.pathname
  const moreActive = extra.some(({ to }) => current === to || current.startsWith(`${to}/`))
  const link = (destination: Destination, sheetLink = false) => (
    <DestinationLink
      key={destination.to}
      activeTo={contextDestination}
      destination={destination}
      count={destination.icon === 'review' ? reviewCount : destination.icon === 'download' && !mobile ? downloading : 0}
      sheet={sheetLink}
    />
  )
  const more = (
    <button
      aria-expanded={moreOpen}
      aria-haspopup="dialog"
      aria-controls={moreOpen ? 'more-navigation' : undefined}
      className={`${styles.navLink} ${moreActive ? styles.active : ''}`}
      onClick={() => setMoreOpen(true)}
      ref={moreButton}
      type="button"
    >
      <Icon name="more" />
      {inSettings ? 'Settings' : 'More'}
      {mobile && !inSettings && reviewCount > 0 && <Badge count={reviewCount} review />}
    </button>
  )
  const sfwButton = <SfwButton enabled={sfw.enabled} onToggle={sfw.toggle} />
  const back = <ReturnLink className={styles.back} to={returnTo}>← Back to application</ReturnLink>

  return (
    <div className={`${styles.shell} ${inSettings ? styles.settings : ''} ${sfw.enabled ? styles.sfw : ''}`}>
      <PageScroll />
      {mobile ? (
        <header className={styles.mobileTop} data-nav-top="">
          <Brand />
          {sfwButton}
        </header>
      ) : (
        <aside className={styles.sidebar}>
          <div className={styles.brandRow}><Brand />{inSettings && sfwButton}</div>
          {inSettings ? <>
            {back}
            <SettingsRail />
          </> : <>
            <nav className={styles.navGroup} aria-label="Primary navigation">
              {visible.map((item) => link(item))}
              {more}
            </nav>
            <nav className={styles.navBottom} aria-label="System navigation">
              {sfwButton}
              {destinations.filter(({ show }) => show === 'footer').map((item) => link(item))}
            </nav>
          </>}
        </aside>
      )}

      <DownloadFeedback>
        <div className={styles.content}>{children}</div>
      </DownloadFeedback>

      {mobile && (
        <nav data-nav-bottom="" className={styles.mobileBottom} aria-label={inSettings ? 'Settings controls' : 'Primary navigation'}>
          {inSettings ? back : visible.map((item) => link(item))}
          {more}
        </nav>
      )}

      {moreOpen && (
        <div
          className={styles.sheetBackdrop}
          onMouseDown={(event) => {
            if (event.currentTarget === event.target) {
              setMoreOpen(false)
              moreButton.current?.focus()
            }
          }}
        >
          <div
            aria-label="Navigation"
            aria-modal="true"
            className={styles.sheet}
            id="more-navigation"
            ref={sheet}
            role="dialog"
          >
            <div className={styles.sheetHeader}>
              <strong>{inSettings ? 'Settings' : 'Go to'}</strong>
              <button
                aria-label="Close navigation"
                className={styles.closeButton}
                onClick={() => {
                  setMoreOpen(false)
                  moreButton.current?.focus()
                }}
                ref={closeButton}
                type="button"
              >
                &times;
              </button>
            </div>
            {inSettings ? <SettingsRail /> : <nav aria-label="Additional destinations">
              {extra.map((item) => link(item, true))}
            </nav>}
          </div>
        </div>
      )}
    </div>
  )
}

function SfwButton({ enabled, onToggle }: { enabled: boolean; onToggle: () => void }) {
  return (
    <button
      aria-label="SFW mode"
      aria-pressed={enabled}
      className={styles.sfwButton}
      onClick={onToggle}
      title={enabled ? 'Turn off SFW mode to show images' : 'Turn on SFW mode to blur images'}
      type="button"
    >
      <svg aria-hidden="true" className={styles.icon} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round">
        <path d="M12 3 4 6v6c0 4 4 7 8 9 4-2 8-5 8-9V6l-8-3Z" />
        {enabled && <path d="m8 12 3 3 5-6" />}
      </svg>
      <span>SFW</span>
    </button>
  )
}

function Brand() {
  return (
    <Link aria-label="prdb-fab home" className={styles.brand} to="/">
      <BrandLogo />
      <span>prdb-fab</span>
    </Link>
  )
}

function Badge({ count, review }: { count: number; review: boolean }) {
  const description = review ? 'Waiting for review' : 'Outstanding Downloads'
  return (
    <span
      aria-label={`${description}: ${count.toLocaleString('en')}`}
      className={`${styles.badge} ${review ? styles.review : ''}`}
      role="img"
      title={description}
    >
      {count > 99 ? '99+' : count}
    </span>
  )
}

function DestinationLink({ destination, activeTo, count, sheet }: {
  destination: Destination
  activeTo: string | null
  count: number
  sheet: boolean
}) {
  const { pathname, search, hash } = useLocation()
  const { label, shortLabel, to, icon } = destination
  const routeActive = pathname === to || pathname.startsWith(`${to}/`)
  const active = routeActive || activeTo === to
  return (
    <Link
      aria-current={routeActive ? 'page' : active ? 'location' : undefined}
      className={`${sheet ? styles.sheetLink : styles.navLink} ${active ? styles.active : ''}`}
      title={label}
      to={to === '/settings' ? { pathname: to, search: `?from=${encodeURIComponent(pathname + search + hash)}` } : to}
    >
      <Icon name={icon} />
      <span>{sheet ? label : shortLabel ?? label}</span>
      {count > 0 && <Badge count={count} review={icon === 'review'} />}
    </Link>
  )
}

function releaseContextDestination(pathname: string, search: string): string | null {
  if (pathname !== '/releases') return null

  const parameters = new URLSearchParams(search)
  const from = parameters.get('from')
  if (from?.startsWith('/') && !from.startsWith('//')) {
    const fromPath = from.split('?')[0]
    if (fromPath === '/') return '/'
    for (const destination of destinations) {
      if (fromPath === destination.to || fromPath.startsWith(`${destination.to}/`)) {
        return destination.to
      }
    }
  }

  if (parameters.has('site')) return '/sites'
  if (parameters.has('actor')) return '/actors'
  if (parameters.has('video')) return '/'
  return null
}

function Icon({ name }: { name: IconName }) {
  const common = {
    fill: 'none',
    stroke: 'currentColor',
    strokeLinecap: 'round' as const,
    strokeLinejoin: 'round' as const,
    strokeWidth: 1.7,
  }

  return (
    <svg aria-hidden="true" className={styles.icon} viewBox="0 0 24 24">
      {name === 'dashboard' && <path d="M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z" {...common} />}
      {name === 'new' && <path d="m12 3 1.5 5.5L19 10l-5.5 1.5L12 17l-1.5-5.5L5 10l5.5-1.5L12 3Zm7 12 .6 2.4L22 18l-2.4.6L19 21l-.6-2.4L16 18l2.4-.6L19 15Z" fill="currentColor" />}
      {name === 'search' && <path d="m20 20-4.3-4.3m2.3-5.2a7.5 7.5 0 1 1-15 0 7.5 7.5 0 0 1 15 0Z" {...common} />}
      {name === 'sites' && <path d="M3 5h18v14H3zM3 9h18M7 7h.1" {...common} />}
      {name === 'actors' && <path d="M8.5 11a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7Zm7-1a3 3 0 1 0 0-6m-7 9C5.3 13 3 14.8 3 17.2V20h11v-2.8c0-2.4-2.3-4.2-5.5-4.2Zm7 0c2.9 0 5.5 1.7 5.5 4v3h-5" {...common} />}
      {name === 'wanted' && <path d="M6.5 4h11v16L12 15.7 6.5 20V4Z" {...common} />}
      {name === 'download' && <path d="M12 3v12m-5-5 5 5 5-5M4 15v4q0 2 2 2h12q2 0 2-2v-4" {...common} />}
      {name === 'library' && <path d="M4 3v18M9 3v18M14 4l6 16M2 8h4M7 15h4" {...common} />}
      {name === 'review' && <path d="M3 13l4-9h10l4 9v7H3zM3 13h5l2 3h4l2-3h5" {...common} />}
      {name === 'log' && <path d="M6 3h12v18H6V3Zm3 5h6m-6 4h6m-6 4h4" {...common} />}
      {name === 'status' && <path d="M4 18V9m5 9V5m5 13v-7m5 7V3M3 21h18" {...common} />}
      {name === 'settings' && <path d="M12 15.2a3.2 3.2 0 1 0 0-6.4 3.2 3.2 0 0 0 0 6.4Zm8-3.2-2.1-1 .2-2.3-2.2-2.2-2.3.3-1-2.2H9.4l-1 2.2-2.3-.3-2.2 2.2.2 2.3L2 12l1.1 3 2.3.4.7 2.2 3 1.2 1.8-1.5 1.8 1.5 3-1.2.7-2.2 2.3-.4 1.1-3Z" {...common} />}
      {name === 'more' && <path d="M5 12h.01M12 12h.01M19 12h.01" stroke="currentColor" strokeLinecap="round" strokeWidth="3" />}
    </svg>
  )
}
