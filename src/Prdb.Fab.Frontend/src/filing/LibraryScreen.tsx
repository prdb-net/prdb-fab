import { useEffect } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useLocation } from 'react-router'

import {
  readLibrary,
  readLibraryVerification,
  requestLibraryVerification,
  type LibraryEntrySort,
} from '../api/client.ts'
import { CardGridLoading, LibraryGrid } from '../catalogue/Grid.tsx'
import { VideoFilters } from '../catalogue/VideoFilters.tsx'
import { Icon } from '../ui/Icon.tsx'
import { useGridQuery } from '../ui/gridQuery.ts'
import list from '../ui/List.module.css'
import { Filters, ListPage, ListResults } from '../ui/ListPage.tsx'
import { choice, useListAddress } from '../ui/paging.ts'
import { SearchField } from '../ui/SearchField.tsx'
import { LibraryCardActions } from './LibraryCardActions.tsx'
import styles from './LibraryScreen.module.css'

/**
 * ADR 0009's background pass, as a filter. "Not confirmed" is both halves of
 * held — a file the pass could not account for, and one it has not reached yet
 * — because to somebody looking for what is missing those are the same
 * sentence. The status page's Gap links straight in here.
 */
const confirmations = ['', 'no', 'yes'] as const

/** ADR 0055's orders, in the order they are offered. */
const sorts: readonly LibraryEntrySort[] = [
  'FiledAtDescending',
  'FiledAtAscending',
  'TitleAscending',
  'TitleDescending',
]

const sortLabels: Record<LibraryEntrySort, string> = {
  FiledAtDescending: 'Recently filed',
  FiledAtAscending: 'Filed longest ago',
  TitleAscending: 'Title, A–Z',
  TitleDescending: 'Title, Z–A',
}

const noFilters = { search: null, site: null, actor: null, quality: null, confirmed: null, filter: null }

export function LibraryScreen() {
  const location = useLocation()
  const { parameters, change } = useListAddress()
  const search = parameters.get('search') ?? ''
  const site = parameters.get('site') ?? ''
  const actor = parameters.get('actor') ?? ''
  const quality = parameters.get('quality') ?? ''
  const confirmed = choice(parameters.get('confirmed'), confirmations, '')
  const inProgress = parameters.get('filter') === 'Outstanding'
  const sort = choice(parameters.get('sort'), sorts, 'FiledAtDescending')
  const library = useGridQuery({
    queryKey: ['library', search, site, actor, quality, confirmed, sort, inProgress],
    read: (page, signal) => readLibrary({ search, site, actor, quality, confirmed, sort, page, inProgress }, signal),
    rows: (data) => data.entries,
  })
  const data = library.data?.first
  const total = library.data?.total ?? 0
  const filters = [
    { key: 'search', label: search && `Title · ${search}` },
    { key: 'site', label: site && `Site · ${data?.filters.sites.find((item) => String(item.id) === site)?.name ?? site}` },
    { key: 'actor', label: actor && `Actor · ${data?.filters.actors.find((item) => String(item.id) === actor)?.name ?? actor}` },
    { key: 'quality', label: quality && `Quality · ${quality}` },
    { key: 'confirmed', label: confirmed && (confirmed === 'yes' ? 'Confirmed' : 'Not confirmed') },
  ].filter((item) => item.label)
  const active = filters.filter((item) => item.key !== 'search').length
  const filtered = filters.length > 0 || inProgress
  // These filter options describe the whole held Library, not just this page.
  const hasHeldEntries = total > 0 || (data?.filters.qualities.length ?? 0) > 0

  const filter = (name: string, value: string) => change({ [name]: value }, { replace: true })

  return (
    <ListPage
      busy={library.isFetching}
      count={data && `${total.toLocaleString('en')} ${total === 1 ? 'video' : 'videos'}`}
      title="Library"
    >
      {(hasHeldEntries || filtered) && (
        <div className={list.controls}>
          <SearchField
            apply={(value) => change({ search: value }, { replace: true })}
            label="Search Library"
            live
            value={search}
          />
          <Filters active={active}>
            <select aria-label="Site" className={list.field} name="site" onChange={(event) => filter('site', event.target.value)} value={site}>
              <option value="">All Sites</option>
              {data?.filters.sites.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
            </select>
            <select aria-label="Actor" className={list.field} name="actor" onChange={(event) => filter('actor', event.target.value)} value={actor}>
              <option value="">All Actors</option>
              {data?.filters.actors.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
            </select>
            <select aria-label="Quality" className={list.field} name="quality" onChange={(event) => filter('quality', event.target.value)} value={quality}>
              <option value="">All Qualities</option>
              {data?.filters.qualities.map((item) => <option key={item}>{item}</option>)}
            </select>
            <select aria-label="Verification" className={list.field} name="confirmed" onChange={(event) => filter('confirmed', event.target.value)} value={confirmed}>
              <option value="">Everything held</option>
              <option value="no">Not confirmed</option>
              <option value="yes">Confirmed</option>
            </select>
            <select
              aria-label="Sort by"
              className={list.field}
              name="sort"
              onChange={(event) => filter('sort', event.target.value === 'FiledAtDescending' ? '' : event.target.value)}
              value={sort}
            >
              {sorts.map((value) => <option key={value} value={value}>{sortLabels[value]}</option>)}
            </select>
          </Filters>
          <VideoFilters
            choices={['Held', 'Outstanding']}
            filter={inProgress ? 'Outstanding' : 'Held'}
            choose={(value) => change({ filter: value === 'Outstanding' ? value : null })}
          >
            <Link
              className={list.chip}
              title="Search the Catalogue for Videos you do not have yet"
              to={`/search?filter=Available${search ? `&search=${encodeURIComponent(search)}` : ''}`}
            >
              Not held <Icon name="external" />
            </Link>
          </VideoFilters>
        </div>
      )}
      {filters.length > 0 && (
        <div aria-label="Active filters" className={styles.activeFilters} role="group">
          {filters.map(({ key, label }) => (
            <button aria-label={`Remove filter ${label}`} className={list.chip} key={key} onClick={() => filter(key, '')} type="button">
              <span>{label}</span> <span aria-hidden="true">×</span>
            </button>
          ))}
          <button className={styles.clear} onClick={() => change(noFilters)} type="button">Clear all</button>
        </div>
      )}
      <Verification sort={sort} />
      <ListResults
        empty={hasHeldEntries ? <>
          <strong>Nothing in the Library matches.</strong>
          <p><button className={list.button} onClick={() => change(noFilters)} type="button">Clear filters</button></p>
        </> : <>
          <strong>Your Library starts here.</strong>
          <p>Download a Video to start your Library. Its files and artwork will appear here after filing.</p>
          <p><Link to="/">Browse Videos</Link> · <Link to="/downloads">View Downloads</Link></p>
          <p>Expected something here? <Link to="/status">Check Status</Link>.</p>
        </>}
        loading={<CardGridLoading />}
        of="the Library"
        query={library}
      >
        {(entries) => (
          <LibraryGrid
            entries={entries}
            menu={(entry) => <LibraryCardActions entry={entry} returnTo={location.pathname + location.search} />}
          />
        )}
      </ListResults>
    </ListPage>
  )
}

/**
 * ADR 0066's maintenance, in one line. What it found is worth seeing on every
 * visit; what it does and the way to ask for it are worth one click.
 */
function Verification({ sort }: { sort: LibraryEntrySort }) {
  const cache = useQueryClient()
  const verification = useQuery({
    queryKey: ['library-verification'],
    queryFn: readLibraryVerification,
    refetchInterval: (query) => Number(query.state.data?.pending ?? 0) > 0 ? 2000 : 10000,
  })
  const recheck = useMutation({
    mutationFn: requestLibraryVerification,
    onSuccess: async (progress) => {
      cache.setQueryData(['library-verification'], progress)
      await cache.invalidateQueries({ queryKey: ['library'] })
    },
  })
  const pending = Number(verification.data?.pending ?? 0)
  const unconfirmed = Number(verification.data?.unconfirmed ?? 0)
  const total = Number(verification.data?.total ?? 0)

  useEffect(() => {
    void cache.invalidateQueries({ queryKey: ['library'] })
  }, [cache, pending])

  return (
    <>
      {total > 0 && (
        <div className={styles.verification}>
          {unconfirmed > 0 && (
            <Link to={`/library?confirmed=no${sort === 'FiledAtDescending' ? '' : `&sort=${sort}`}`}>
              {unconfirmed} {unconfirmed === 1 ? 'file' : 'files'} not confirmed
            </Link>
          )}
          <details>
          <summary>
            <span role="status">
              {pending > 0
                ? `Checking Library files: ${total - pending} of ${total}`
                : 'Library files checked'}
              {unconfirmed === 0 && ' · all confirmed'}
            </span>
          </summary>
          <p>Checks run in the background. Files remain held and do not trigger replacement Downloads.</p>
          <div className={styles.rechecks}>
            <button className={list.button} disabled={recheck.isPending || pending > 0} onClick={() => recheck.mutate(true)} type="button">
              Recheck unconfirmed files
            </button>
            <button className={list.button} disabled={recheck.isPending || pending > 0} onClick={() => recheck.mutate(false)} type="button">
              Recheck all Library files
            </button>
          </div>
          </details>
        </div>
      )}
      {(verification.isError || recheck.isError) && (
        <p className={list.notice} role="alert">The Library check could not be read or requested. Please try again.</p>
      )}
    </>
  )
}
