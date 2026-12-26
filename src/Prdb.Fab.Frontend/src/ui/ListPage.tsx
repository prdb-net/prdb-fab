import { useEffect, useId, useRef, useState, type ReactNode } from 'react'
import type { UseInfiniteQueryResult } from '@tanstack/react-query'
import { Link, useLocation, useSearchParams } from 'react-router'

import { InfoHelp } from './InfoHelp.tsx'
import { ReturnLink } from './navigation.tsx'
import styles from './List.module.css'
import { Loaded } from './Loaded.tsx'
import { PageNotice } from './PageNotice.tsx'
import { LoadMore } from './LoadMore.tsx'
import { readPage } from './paging.ts'
import type { GridData } from './gridQuery.ts'

const cardSizeKey = 'prdb-fab.card-size'
const sizes = ['Compact', 'Standard', 'Large'] as const
type CardSize = typeof sizes[number]

function readSize(): CardSize {
  try {
    const stored = localStorage.getItem(cardSizeKey)
    return sizes.find((size) => size === stored) ?? 'Standard'
  } catch {
    return 'Standard'
  }
}

/** The frame of every list: what it is, how much of it there is, and what acts on all of it. */
export function ListPage({
  title,
  back,
  help,
  count,
  aside,
  busy = false,
  children,
}: {
  title: string
  back?: { to: string; label: string }
  help?: ReactNode
  /** The size of the list in words, once it is known. */
  count?: ReactNode
  aside?: ReactNode
  busy?: boolean
  children: ReactNode
}) {
  const heading = <h1>{title}</h1>
  const [size, setSize] = useState(readSize)
  useEffect(() => {
    const sync = (event: StorageEvent) => {
      if (event.key === cardSizeKey || event.key === null) setSize(readSize())
    }
    window.addEventListener('storage', sync)
    return () => window.removeEventListener('storage', sync)
  }, [])

  return (
    <main aria-busy={busy} className={styles.page} data-card-size={size}>
      {back && <ReturnLink className={styles.back} to={back.to}>← {back.label}</ReturnLink>}
      <header className={styles.heading}>
        {help ? <InfoHelp heading={heading} label={title}>{help}</InfoHelp> : heading}
        {count && <span className={styles.count}>{count}</span>}
        {aside && <div className={styles.aside}>{aside}</div>}
        <label className={styles.size}>
          <svg aria-hidden="true" width="17" height="17" viewBox="0 0 16 16" fill="currentColor">
            <path d="M1 1h6v6H1zM9 1h6v6H9zM1 9h6v6H1zM9 9h6v6H9z" />
          </svg>
          <select
            aria-label="Card size"
            title="Card size"
            value={size}
            onChange={(event) => {
              const next = event.target.value as CardSize
              setSize(next)
              try { localStorage.setItem(cardSizeKey, next) } catch { /* Storage is optional. */ }
            }}
          >
            {sizes.map((name) => <option key={name}>{name}</option>)}
          </select>
        </label>
      </header>
      {children}
    </main>
  )
}

/**
 * What a list found, in each state a read can be in.
 *
 * The controls around it stay where they are throughout: a list that is asked
 * something else keeps showing its last answer, dimmed, until the next one
 * arrives, so neither the search field nor the reader's place is taken away.
 */
export function ListResults<T, Row>({
  query,
  display,
  of,
  loading,
  empty,
  children,
}: {
  query: UseInfiniteQueryResult<GridData<T, Row>>
  /** A just-started Download may stay in place even in a ready-only grid. */
  display?: Pick<GridData<T, Row>, 'items' | 'starts'>
  /** What is being read, as it appears mid-sentence: "the Library". */
  of: string
  loading: ReactNode
  empty: ReactNode
  children: (items: Row[]) => ReactNode
}) {
  const { data } = query
  const waiting = query.isPlaceholderData
  const grid = useGridPosition(waiting ? undefined : display?.starts ?? data?.starts)
  const [parameters] = useSearchParams()

  if (data === undefined) {
    return query.isPending
      ? <><p className={styles.srOnly} role="status">Loading {of}…</p>{loading}</>
      : <Loaded query={query} of={of}>{() => null}</Loaded>
  }

  const { page, pages, total, items } = data
  const cards = display?.items ?? items
  const retained = cards.length - items.length
  const unavailable = !waiting && page > pages && cards.length === 0
  const first = new URLSearchParams(parameters)
  first.delete('page')
  const progress = []
  if (waiting) progress.push('Updating results…')
  else if (query.isFetchingNextPage) progress.push('Loading more…')
  else if (!unavailable && items.length > 0 && pages > 1) {
    const ofTotal = items.length <= total ? ` of ${total.toLocaleString('en')}` : ''
    progress.push(`${items.length.toLocaleString('en')}${ofTotal} loaded`)
    if (!query.hasNextPage) progress.push('End of results')
  }
  if (!waiting && retained > 0) progress.push(`${retained} ${retained === 1 ? 'Download' : 'Downloads'} kept in view`)

  return (
    <>
      {query.isRefetchError && (
        <p className={styles.notice} role="alert">
          Could not refresh {of}. This is the last answer.{' '}
          <button className={styles.button} disabled={query.isFetching} onClick={() => void query.refetch()} type="button">
            Try again
          </button>
        </p>
      )}
      {!waiting && !unavailable && page > 1 && (
        <Link className={styles.back} to={{ search: first.toString() }}>↑ Back to start</Link>
      )}
      {unavailable
        ? <PageNotice page={page} pages={pages} unavailable />
        : <div className={waiting ? styles.waiting : undefined} inert={waiting} ref={grid}>
            {cards.length === 0 ? <div className={styles.empty}>{empty}</div> : children(cards)}
          </div>}
      <div className={styles.gridFooter}>
        <span role="status">{progress.join(' · ')}</span>
        {!unavailable && <LoadMore query={query} label="results" />}
      </div>
    </>
  )
}

/** Replace the current history entry only as the reader crosses a batch.
 * The Preview owns its address and Back closes it in one step. */
function useGridPosition(starts?: GridData<unknown, unknown>['starts']) {
  const ref = useRef<HTMLDivElement>(null)
  const [parameters, setParameters] = useSearchParams()
  const { pathname, search } = useLocation()
  useEffect(() => {
    const cards = ref.current?.querySelector('ul')?.children
    if (!cards || !starts || starts.length < 2 || parameters.has('preview')) return
    const update = () => {
      // Navigation can precede React's cleanup. A delayed scroll event from
      // the previous grid must never replace a new search or an open Preview.
      if (window.location.pathname !== pathname || window.location.search !== search) return
      // A very tall viewport can fit several batches without scrolling.
      const line = window.scrollY > 0 ? window.innerHeight / 3 : 0
      let low = 0
      let high = starts.length
      while (high - low > 1) {
        const mid = Math.floor((high + low) / 2)
        if (cards[starts[mid].index]?.getBoundingClientRect().top <= line) low = mid
        else high = mid
      }
      const at = starts[low]
      if (at.page === readPage(parameters)) return
      const next = new URLSearchParams(parameters)
      if (at.page === 1) next.delete('page')
      else next.set('page', String(at.page))
      setParameters(next, { replace: true, preventScrollReset: true })
    }
    // Stepping inside Preview can have moved the grid while its URL was frozen.
    let timer: number
    const schedule = () => {
      window.clearTimeout(timer)
      timer = window.setTimeout(update, 80)
    }
    schedule()
    window.addEventListener('scroll', schedule, { passive: true })
    window.addEventListener('resize', schedule)
    return () => {
      window.clearTimeout(timer)
      window.removeEventListener('scroll', schedule)
      window.removeEventListener('resize', schedule)
    }
  }, [parameters, pathname, search, setParameters, starts])
  return ref
}

/**
 * The controls that narrow a list. Where there is no room for them beside the
 * search they fold behind one button that says how many are in use, because on
 * a phone five menus are more of the first screen than the list is.
 */
export function Filters({ active, children }: { active: number; children: ReactNode }) {
  const [open, setOpen] = useState(false)
  const id = useId()

  return (
    <div className={styles.filters}>
      <button
        aria-controls={id}
        aria-expanded={open}
        className={`${styles.button} ${styles.filtersToggle}`}
        onClick={() => setOpen(!open)}
        type="button"
      >
        Filters{active > 0 && <span className={styles.badge}>{active}</span>}
      </button>
      <div className={styles.filterFields} data-open={open} id={id}>{children}</div>
    </div>
  )
}
