import { useId, useState, type ReactNode } from 'react'
import type { UseQueryResult } from '@tanstack/react-query'

import { InfoHelp } from './InfoHelp.tsx'
import styles from './List.module.css'
import { Loaded } from './Loaded.tsx'
import { PageNotice } from './PageNotice.tsx'
import { Pager } from './Pager.tsx'
import { readPaged, type Paged } from './paging.ts'

/** The frame of every list: what it is, how much of it there is, and what acts on all of it. */
export function ListPage({
  title,
  help,
  count,
  aside,
  busy = false,
  children,
}: {
  title: string
  help?: ReactNode
  /** The size of the list in words, once it is known. */
  count?: ReactNode
  aside?: ReactNode
  busy?: boolean
  children: ReactNode
}) {
  const heading = <h1>{title}</h1>

  return (
    <main aria-busy={busy} className={styles.page}>
      <header className={styles.heading}>
        {help ? <InfoHelp heading={heading} label={title}>{help}</InfoHelp> : heading}
        {count && <span className={styles.count}>{count}</span>}
        {aside && <div className={styles.aside}>{aside}</div>}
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
export function ListResults<T>({
  query,
  paged,
  page,
  of,
  goTo,
  loading,
  empty,
  children,
}: {
  query: UseQueryResult<T>
  /** Where the page and the total are in the answer. */
  paged: (data: T) => Paged
  /** The page the address asks for, which may not be the one on screen yet. */
  page: number
  /** What is being read, as it appears mid-sentence: "the Library". */
  of: string
  goTo: (page: number) => void
  loading: ReactNode
  empty: ReactNode
  children: (data: T) => ReactNode
}) {
  const { data } = query

  if (data === undefined) {
    return query.isPending
      ? <><p className={styles.srOnly} role="status">Loading {of}…</p>{loading}</>
      : <Loaded query={query} of={of}>{() => null}</Loaded>
  }

  const shown = readPaged(paged(data))
  const waiting = query.isPlaceholderData
  const unavailable = !waiting && page > shown.pages

  return (
    <>
      <p className={styles.srOnly} role="status">
        {waiting ? `Loading page ${page}. Showing the previous results until it arrives.` : ''}
      </p>
      {query.isError && (
        <p className={styles.notice} role="alert">
          Could not refresh {of}. This is the last answer.{' '}
          <button className={styles.button} disabled={query.isFetching} onClick={() => void query.refetch()} type="button">
            Try again
          </button>
        </p>
      )}
      {unavailable
        ? <PageNotice page={page} pages={shown.pages} unavailable />
        : <div className={waiting ? styles.waiting : undefined}>
            {shown.total === 0 ? <div className={styles.empty}>{empty}</div> : children(data)}
          </div>}
      {!unavailable && <Pager busy={waiting} goTo={goTo} page={shown.page} pages={shown.pages} />}
    </>
  )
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
