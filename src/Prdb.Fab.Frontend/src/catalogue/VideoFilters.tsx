import { useEffect, useRef, useState, type ReactNode, type RefObject } from 'react'

import type { CatalogueVideoFilter } from '../api/client.ts'
import list from '../ui/List.module.css'
import { useListAddress } from '../ui/paging.ts'
import { filterLabels, quickFilters } from './videoChoices.ts'

const descriptions: Partial<Record<CatalogueVideoFilter, string>> = {
  Outstanding: 'Queued, downloading or being processed, including additional copies',
  Available: 'Neither in the Library nor in progress',
}

/** One selection across all the grids. Older ready and held links still open
 * their original selection, and disappear when another choice is made. */
export function VideoFilters({ filter, choices = quickFilters, choose, children, nested = false }: {
  filter: CatalogueVideoFilter
  choices?: readonly CatalogueVideoFilter[]
  choose?: (next: CatalogueVideoFilter) => void
  children?: ReactNode
  nested?: boolean
}) {
  const { change } = useListAddress()
  const group = useRef<HTMLDivElement>(null)
  function select(value: CatalogueVideoFilter) {
    const next = value === filter ? choices[0] : value
    if (choose) choose(next)
    else change({ filter: next === 'All' ? null : next, held: null, ready: null })
  }
  return (
    <div aria-label="Video status" className={list.chips} ref={group} role="group">
      {choices.map((value) => (
        <button
          aria-pressed={filter === value}
          className={list.chip}
          key={value}
          onClick={() => select(value)}
          title={descriptions[value]}
          type="button"
        >
          {filterLabels[value]}
        </button>
      ))}
      {children}
      {!nested && <BackToFilters group={group} />}
    </div>
  )
}

function BackToFilters({ group }: { group: RefObject<HTMLDivElement | null> }) {
  const [away, setAway] = useState(false)
  useEffect(() => {
    const target = group.current
    if (!target) return
    if (typeof IntersectionObserver === 'undefined') {
      const update = () => setAway(target.getBoundingClientRect().bottom <= 0)
      update()
      window.addEventListener('scroll', update, { passive: true })
      return () => window.removeEventListener('scroll', update)
    }
    const observer = new IntersectionObserver(([entry]) => setAway(!entry.isIntersecting && entry.boundingClientRect.bottom <= 0))
    observer.observe(target)
    return () => observer.disconnect()
  }, [group])

  if (!away) return null
  function jump() {
    const target = group.current
    if (!target) return
    const bottom = target.getBoundingClientRect().bottom + window.scrollY
    target.querySelector<HTMLButtonElement>('[aria-pressed="true"]')?.focus({ preventScroll: true })
    const behavior = window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth'
    if (bottom < window.innerHeight * 0.75) window.scrollTo({ top: 0, behavior })
    else target.scrollIntoView({ block: 'center', behavior })
  }
  return (
    <button aria-label="Back to filters" className={list.backToFilters} data-back-to-filters="" onClick={jump} type="button">
      <svg aria-hidden="true" viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
        <path d="M10 17V4M4 10l6-6 6 6" />
      </svg>
      <span>Filters</span>
    </button>
  )
}
