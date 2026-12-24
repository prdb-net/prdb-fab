import type { CatalogueVideoFilter } from '../api/client.ts'

/** The populations of Videos a list can be narrowed to, in the words its cards use. */
export const filterLabels: Record<CatalogueVideoFilter, string> = {
  All: 'All videos',
  DownloadReady: 'Ready to download',
  NeedsSearch: 'Needs a Release',
  Available: 'Not held or downloading',
  Outstanding: 'Downloading',
  Held: 'In Library',
  Wanted: 'Wanted',
}
