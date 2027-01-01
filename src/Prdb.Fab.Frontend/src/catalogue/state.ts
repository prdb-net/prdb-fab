import type { CataloguePlatform, CatalogueVideoFilter, VideoSelection, WantedVideoSort } from '../api/client.ts'

/**
 * The filters identify a list. useGridQuery keeps all its pages together.
 */
export const whatsNewKey = (latest: boolean, favourites: boolean, filter: CatalogueVideoFilter, platform: CataloguePlatform) =>
  ['catalogue', 'whats-new', latest, favourites, filter, platform] as const

export const arrivalsKey = ['catalogue', 'whats-new', 'arrivals'] as const

/** ADR 0007's list, read. Its own key, because it is a different question. */
export const wantedKey = (search: string, filter: CatalogueVideoFilter, sort: WantedVideoSort) =>
  ['catalogue', 'wanted', search, filter, sort] as const

export const sitesKey = (search: string, scope: string, filter: CatalogueVideoFilter) =>
  ['catalogue', 'sites', 'all', search, scope, filter] as const

export const siteKey = (id: string, search: string, selection: VideoSelection) =>
  ['catalogue', 'sites', id, search, selection] as const

export const actorsKey = (search: string, scope: string, filter: CatalogueVideoFilter) =>
  ['catalogue', 'actors', 'all', search, scope, filter] as const

export const actorKey = (id: string, search: string, selection: VideoSelection) =>
  ['catalogue', 'actors', id, search, selection] as const
