import styles from './Icon.module.css'

export type IconName =
  | 'check'
  | 'delete'
  | 'download'
  | 'external'
  | 'favourite'
  | 'ignored'
  | 'library'
  | 'more'
  | 'releases'
  | 'search'
  | 'site'
  | 'wanted'

/** What each icon draws. A heart is a Favourite and a bookmark is Wanted, everywhere. */
const paths: Record<IconName, string> = {
  check: 'M4 12l5 5L20 6',
  delete: 'M5 7h14M9 7V4h6v3m-8 0 1 13h8l1-13M10 11v5m4-5v5',
  download: 'M12 3v12m-5-5 5 5 5-5M4 15v4q0 2 2 2h12q2 0 2-2v-4',
  external: 'M14 4h6v6m0-6-9 9M18 13v6H5V6h6',
  favourite: 'M12 20S4 15.6 4 9.5A4.5 4.5 0 0 1 12 6.7a4.5 4.5 0 0 1 8 2.8C20 15.6 12 20 12 20Z',
  ignored: 'M12 3.5a8.5 8.5 0 1 1 0 17 8.5 8.5 0 0 1 0-17ZM6 6l12 12',
  library: 'M4 3v18M9 3v18M14 4l6 16M2 8h4M7 15h4',
  more: 'M5 12h.01M12 12h.01M19 12h.01',
  releases: 'M5 4h14v16H5V4Zm4 4h6m-6 4h6m-6 4h4',
  search: 'm20 20-4.3-4.3m2.3-5.2a7.5 7.5 0 1 1-15 0 7.5 7.5 0 0 1 15 0Z',
  site: 'M4 20V8l8-4 8 4v12M8 11h.01M12 11h.01M16 11h.01M8 15h.01M12 15h.01M16 15h.01M10 20v-2h4v2',
  wanted: 'M6.5 4h11v16L12 15.7 6.5 20V4Z',
}

export function Icon({ name, active = false }: { name: IconName; active?: boolean }) {
  return (
    <svg
      aria-hidden="true"
      className={styles.icon}
      fill={active ? 'currentColor' : 'none'}
      stroke="currentColor"
      strokeLinecap="round"
      strokeLinejoin="round"
      strokeWidth={name === 'more' ? 3 : 1.8}
      viewBox="0 0 24 24"
    >
      <path d={paths[name]} />
    </svg>
  )
}
