import type { CataloguePlatform, CatalogueVideoFilter, VideoSelection } from '../api/client.ts'
import { withReturn } from '../ui/navigation.tsx'
import { choice } from '../ui/paging.ts'

export const quickFilters = ['All', 'Held', 'Outstanding', 'Available'] as const

export const browseFilters = [...quickFilters, 'DownloadReady'] as const
export const periods = ['1', '7', '30'] as const

/** Both the server and the calendar label include the UTC day the list ends on. */
export function periodLabel(days: string, through?: string) {
  if (!through) return days === '1' ? 'Today (UTC)' : `Last ${days} days (UTC)`
  const end = Date.parse(through)
  if (!Number.isFinite(end)) return through
  const format = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', timeZone: 'UTC' })
  const start = end - (Number(days) - 1) * 86_400_000
  return `${format.formatRange(start, end)} UTC`
}

export function platformChoice(parameters: URLSearchParams): CataloguePlatform {
  return choice(parameters.get('platform'), ['Fans', 'OnlyFans', 'Fansly'] as const, 'All')
}

export function browseFilter(parameters: URLSearchParams) {
  return choice(parameters.get('filter'), browseFilters, parameters.get('ready') === 'true' ? 'DownloadReady' : 'All')
}

export function contextSelection(parameters: URLSearchParams): VideoSelection {
  const days = periods.find((value) => value === parameters.get('days'))
  const through = parameters.get('through')
  return {
    date: parameters.get('date') === 'Added' ? 'Added' : 'Released',
    filter: parameters.get('held') === 'true' && !parameters.has('filter') ? 'Held' : browseFilter(parameters),
    platform: platformChoice(parameters),
    days,
    through: days && through && /^\d{4}-\d{2}-\d{2}$/.test(through) ? through : undefined,
  }
}

/** A credit opens the Actor's other work on the same platforms, across titles and Sites. */
export function actorPath(prdbId: string, from: string) {
  const platform = platformChoice(new URLSearchParams(from.split('?')[1]))
  return withReturn(`/actors/${prdbId}${platform === 'All' ? '' : `?platform=${platform}`}`, from)
}

export function gridFilter(parameters: URLSearchParams) {
  return choice(parameters.get('filter'), quickFilters, parameters.get('held') === 'true' ? 'Held' : 'All')
}

export function filteredPath(path: string, filter: CatalogueVideoFilter) {
  return filter === 'All' ? path : `${path}?filter=${filter}`
}

/** The populations of Videos a list can be narrowed to, in the words its cards use. */
export const filterLabels: Record<CatalogueVideoFilter, string> = {
  All: 'All videos',
  DownloadReady: 'Ready to download',
  NeedsSearch: 'Needs a Release',
  Available: 'Not held',
  Outstanding: 'In progress',
  Held: 'In Library',
  Wanted: 'Wanted',
}
