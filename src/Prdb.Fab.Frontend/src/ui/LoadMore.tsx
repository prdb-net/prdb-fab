import { useEffect, useRef } from 'react'
import type { UseInfiniteQueryResult } from '@tanstack/react-query'

import styles from './List.module.css'

/** Re-observe after each append so tall viewports fill too. A failed read
 * leaves the same button in place and waits for an explicit retry. */
export function LoadMore({ query, label, nested = false, manual = false }: {
  query: UseInfiniteQueryResult<unknown>
  label: string
  nested?: boolean
  manual?: boolean
}) {
  const marker = useRef<HTMLDivElement>(null)
  const { data, hasNextPage, fetchNextPage, isFetching, isError, isFetchingNextPage, isFetchNextPageError, isPlaceholderData } = query
  const automatic = !manual && hasNextPage && !isFetching && !isError && !isPlaceholderData

  useEffect(() => {
    const target = marker.current
    if (!automatic || !target || !('IntersectionObserver' in window)) return
    let active = true
    const observer = new IntersectionObserver((entries) => {
      if (active && entries.some((entry) => entry.isIntersecting)) {
        active = false
        void fetchNextPage({ cancelRefetch: false })
      }
    }, {
      root: nested ? target.parentElement : null,
      rootMargin: nested ? '0px 0px 64px' : '0px 0px 400px',
    })
    observer.observe(target)
    return () => {
      active = false
      observer.disconnect()
    }
    // A fast local read may finish before React renders the fetching state.
    // Always give the newly appended batch its own observation.
  }, [automatic, data, fetchNextPage, nested])

  if (!hasNextPage || isPlaceholderData) return null

  return (
    <div className={styles.more} ref={marker}>
      {isFetchNextPageError && <span role="alert">Could not load more {label}.</span>}
      <button
        className={styles.button}
        disabled={isFetching}
        onClick={() => void fetchNextPage({ cancelRefetch: false })}
        type="button"
      >
        {isFetchingNextPage ? 'Loading…' : isFetchNextPageError ? 'Try again' : 'Load more'}
      </button>
    </div>
  )
}
