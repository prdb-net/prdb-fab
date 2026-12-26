import type { CatalogueVideoFilter } from '../api/client.ts'
import { choice } from '../ui/paging.ts'

export const quickFilters = ['All', 'Held', 'Outstanding', 'Available'] as const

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
