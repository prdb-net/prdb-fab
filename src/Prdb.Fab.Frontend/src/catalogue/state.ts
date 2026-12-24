import type { CatalogueVideoFilter, WantedVideoSort } from '../api/client.ts'

/**
 * The query keys for the browse surfaces. The page is part of the key, so
 * moving back to one already read shows it out of the cache rather than
 * re-asking for it, and every key starts with `catalogue`, which is what an
 * act that changes a card invalidates.
 */
export const whatsNewKey = (page: number, latest: boolean, favourites: boolean, ready: boolean) =>
  ['catalogue', 'whats-new', page, latest, favourites, ready] as const

export const arrivalsKey = ['catalogue', 'whats-new', 'arrivals'] as const

/** ADR 0007's list, read. Its own key, because it is a different question. */
export const wantedKey = (page: number, search: string, filter: CatalogueVideoFilter, sort: WantedVideoSort) =>
  ['catalogue', 'wanted', page, search, filter, sort] as const

export const sitesKey = (search: string, page: number, scope: string, held: boolean) =>
  ['catalogue', 'sites', 'all', search, page, scope, held] as const

export const siteKey = (id: string, search: string, page: number) =>
  ['catalogue', 'sites', id, search, page] as const

export const actorsKey = (search: string, page: number, scope: string) =>
  ['catalogue', 'actors', 'all', search, page, scope] as const

export const actorKey = (id: string, search: string, page: number) =>
  ['catalogue', 'actors', id, search, page] as const
