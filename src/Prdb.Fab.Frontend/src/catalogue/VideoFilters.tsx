import { useEffect, useRef, useState, type ReactNode, type RefObject } from 'react'

import type { CataloguePlatform, CatalogueVideoFilter } from '../api/client.ts'
import { Icon } from '../ui/Icon.tsx'
import list from '../ui/List.module.css'
import { useListAddress } from '../ui/paging.ts'
import { filterLabels, quickFilters } from './videoChoices.ts'

const descriptions: Partial<Record<CatalogueVideoFilter, string>> = {
  Outstanding: 'Queued, downloading or being processed, including additional copies',
  Available: 'Neither in the Library nor in progress',
}

/** One selection across all the grids. Older ready and held links still open
 * their original selection, and disappear when another choice is made. */
export function VideoFilters({ filter, choices = quickFilters, choose, order, children, nested = false }: {
  filter: CatalogueVideoFilter
  choices?: readonly CatalogueVideoFilter[]
  choose?: (next: CatalogueVideoFilter) => void
  order?: ReactNode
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
    <>
      <div className={nested ? list.nested : list.chips} ref={group}>
        {order}
        <div aria-label="Video status" className={choices.length > 5 ? list.manyChoices : list.choices} role="group">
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
        </div>
        <label className={list.status}>
          <select aria-label="Video status" value={filter} onChange={(event) => select(event.target.value as CatalogueVideoFilter)}>
            {choices.map((value) => <option key={value} value={value}>{filterLabels[value]}</option>)}
          </select>
        </label>
        {children}
      </div>
      {!nested && <BackToFilters group={group} />}
    </>
  )
}

export function FansFilter({ platform }: { platform: CataloguePlatform }) {
  const { change } = useListAddress()
  const active = platform !== 'All'
  return (
    <div className={list.fans}>
      <button
        aria-pressed={active}
        className={list.chip}
        onClick={() => change({ platform: active ? null : 'Fans' })}
        title="Videos from OnlyFans and Fansly"
        type="button"
      >
        Fans only
      </button>
      {active && (
        <label className={list.status}>
          <select aria-label="Fans platform" value={platform} onChange={(event) => change({ platform: event.target.value })}>
            <option value="Fans">Both platforms</option>
            <option value="OnlyFans">OnlyFans</option>
            <option value="Fansly">Fansly</option>
          </select>
        </label>
      )}
    </div>
  )
}

export function FavouritesFilter({ active, title = 'Videos from your favourite Sites or Actors' }: { active: boolean; title?: string }) {
  const { change } = useListAddress()
  return (
    <button
      aria-label="Favourites"
      aria-pressed={active}
      className={`${list.chip} ${list.favourites}`}
      onClick={() => change({ favourites: active ? null : 'true' })}
      title={title}
      type="button"
    >
      <Icon active={active} name="favourite" /> <span>Favourites</span>
    </button>
  )
}

function BackToFilters({ group }: { group: RefObject<HTMLDivElement | null> }) {
  // Observe the original end of the controls, even when the status row sticks.
  const marker = useRef<HTMLSpanElement>(null)
  const [away, setAway] = useState(false)
  useEffect(() => {
    const target = marker.current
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
  }, [])

  function jump() {
    const target = group.current
    if (!target || !marker.current) return
    const bottom = marker.current.getBoundingClientRect().bottom + window.scrollY
    const active = target.querySelector<HTMLButtonElement>('[role="group"] [aria-pressed="true"]')
    const control = active?.offsetWidth ? active : target.querySelector<HTMLSelectElement>(`.${list.status} select`)
    control?.focus({ preventScroll: true })
    const behavior = window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth'
    window.scrollTo({ top: bottom < window.innerHeight * 0.75 ? 0 : bottom - window.innerHeight / 2, behavior })
  }
  return (
    <>
      <span className={list.filterEnd} ref={marker} />
      {away && (
        <button aria-label="Back to filters" className={list.backToFilters} data-back-to-filters="" onClick={jump} type="button">
          <svg aria-hidden="true" viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
            <path d="M10 17V4M4 10l6-6 6 6" />
          </svg>
          <span>Filters</span>
        </button>
      )}
    </>
  )
}
