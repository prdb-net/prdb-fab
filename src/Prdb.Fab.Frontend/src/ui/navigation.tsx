import { useLayoutEffect, useRef, type ComponentProps } from 'react'
import { Link, useLocation, useNavigationType } from 'react-router'

const pages: Record<string, string> = {
  '/': 'What’s new', '/wanted': 'Wanted', '/search': 'Search', '/sites': 'Sites',
  '/actors': 'Actors', '/library': 'Library', '/downloads': 'Downloads', '/releases': 'Releases',
  '/dashboard': 'Dashboard', '/review-queue': 'Review queue', '/status': 'Status', '/operation-log': 'Operation log',
}
const details: Record<string, string> = {
  sites: 'Site', actors: 'Actor', library: 'Library entry', downloads: 'Download',
}

/** Only known, local pages can be supplied as a return address. */
export function returnPage(from: string | null) {
  if (!from || !from.startsWith('/') || from.startsWith('//') || /[\\\r\n\t]/.test(from)) return null
  const [path, query] = from.split(/[?#]/)
  const detail = /^\/(sites|actors|library|downloads)\/[\w-]+$/.exec(path)
  const parameters = new URLSearchParams(query)
  const view = path === '/' && parameters.get('view')
  const label = detail ? details[detail[1]]
    : view === 'sites' ? 'Active Sites' : view === 'actors' ? 'Active Actors' : pages[path]
  if (!label) return null
  return { to: from, label: parameters.has('preview') ? 'Video preview' : label }
}

export function withReturn(path: string, from: string) {
  // Following related Sites and Actors repeatedly must not grow the URL without bound.
  if (from.length > 1500) {
    const source = new URL(from, window.location.origin)
    source.searchParams.delete('from')
    from = source.pathname + source.search
  }
  return `${path}${path.includes('?') ? '&' : '?'}from=${encodeURIComponent(from)}`
}

export function ReturnLink(props: ComponentProps<typeof Link>) {
  return <Link {...props} state={{ restoreScroll: true }} />
}

/**
 * BrowserRouter has no data-router scroll restoration. Remember the history
 * entry for Back/Forward and the list address for an explicit return link.
 * Opening a preview or stepping through it leaves the grid in charge of scrolling.
 */
export function PageScroll() {
  const { pathname, search, key, state } = useLocation()
  const navigation = useNavigationType()
  const positions = useRef(new Map<string, number>())
  const previous = useRef<string | null>(null)
  const params = new URLSearchParams(search)
  params.delete('preview')
  const address = pathname + '?' + params

  useLayoutEffect(() => {
    const before = window.history.scrollRestoration
    window.history.scrollRestoration = 'manual'
    return () => { window.history.scrollRestoration = before }
  }, [])

  useLayoutEffect(() => {
    const saved = positions.current
    const from = previous.current
    previous.current = address
    const returning = state?.restoreScroll
    const target = returning ? saved.get(address) : navigation === 'POP' ? saved.get(key) : undefined
    const changedPage = from && (from.split('?')[0] !== pathname || pathname === '/releases')
    let observer: ResizeObserver | undefined
    const stop = () => observer?.disconnect()

    if (from !== address && (target !== undefined || changedPage)) {
      const restore = () => {
        window.scrollTo(0, target ?? 0)
        if (window.scrollY >= (target ?? 0) - 1) stop()
      }
      // A cold query can initially render just the loading indicator.
      if (target && 'ResizeObserver' in window) {
        observer = new ResizeObserver(restore)
        observer.observe(document.body)
      }
      restore()
    }
    const timer = observer && window.setTimeout(stop, 8000)
    window.addEventListener('wheel', stop, { passive: true })
    window.addEventListener('touchstart', stop, { passive: true })
    window.addEventListener('keydown', stop)
    return () => {
      stop()
      window.clearTimeout(timer)
      window.removeEventListener('wheel', stop)
      window.removeEventListener('touchstart', stop)
      window.removeEventListener('keydown', stop)
      for (const id of [key, address]) {
        saved.delete(id)
        saved.set(id, window.scrollY)
      }
      while (saved.size > 200) saved.delete(saved.keys().next().value!)
    }
  }, [address, key, navigation, pathname, state])
  return null
}
