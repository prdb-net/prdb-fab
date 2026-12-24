import { useQuery } from '@tanstack/react-query'

import { listWanted, type CatalogueVideoFilter, type WantedVideoSort } from '../api/client.ts'
import { AutopilotPanel } from '../settings/AutopilotPanel.tsx'
import list from '../ui/List.module.css'
import { ListPage, ListResults } from '../ui/ListPage.tsx'
import { choice, useListAddress } from '../ui/paging.ts'
import { SearchField } from '../ui/SearchField.tsx'
import { VideoGrid, VideoPreview } from './ContextBrowse.tsx'
import { CardGridLoading } from './Grid.tsx'
import { wantedKey } from './state.ts'
import { SyncControl } from './SyncControl.tsx'
import { filterLabels } from './videoChoices.ts'

const filters: readonly CatalogueVideoFilter[] = ['All', 'DownloadReady', 'NeedsSearch', 'Outstanding', 'Held']

const sorts: readonly WantedVideoSort[] = [
  'WantedDescending',
  'WantedAscending',
  'ReleaseDateDescending',
  'ReleaseDateAscending',
  'TitleAscending',
  'TitleDescending',
]

const sortLabels: Record<WantedVideoSort, string> = {
  WantedDescending: 'Recently wanted',
  WantedAscending: 'Wanted longest',
  ReleaseDateDescending: 'Newest release',
  ReleaseDateAscending: 'Oldest release',
  TitleAscending: 'Title, A–Z',
  TitleDescending: 'Title, Z–A',
}

/**
 * The wanted list, and where setting up ends.
 *
 * ADR 0010 always described this as the last step's destination, with the first
 * sync visibly running, because `VISION.md` measures onboarding by whether it
 * leads to a first download rather than by whether it completes.
 *
 * The list is prdb account state projected locally. ADR 0048 lets a person
 * change it here through the governed backend write path without exposing the
 * account key to the browser.
 */
export function WantedScreen() {
  const { parameters, page, change, goTo } = useListAddress()
  const search = parameters.get('search') ?? ''
  const filter = choice(parameters.get('filter'), filters, 'All')
  const sort = choice(parameters.get('sort'), sorts, 'WantedDescending')
  const wanted = useQuery({
    queryKey: wantedKey(page, search, filter, sort),
    queryFn: () => listWanted(page, search, filter, sort),
    placeholderData: (held) => held,
  })
  const total = Number(wanted.data?.total ?? 0)
  const narrowed = Boolean(search) || filter !== 'All'

  return (
    <ListPage
      aside={<SyncControl surface="wanted" />}
      busy={wanted.isFetching}
      count={wanted.data && `${total.toLocaleString('en')} ${total === 1 ? 'video' : 'videos'}`}
      help={<>
        Changes made here are written back to your connected prdb account.
        Videos you already have are marked <strong>In Library</strong>. For the
        rest, <strong>Download</strong> starts the best eligible Release at your
        preferred Quality or below, and <strong>Find Release</strong> or{' '}
        <strong>Check Releases</strong> opens the Release page.
      </>}
      title="Wanted"
    >
      <AutopilotPanel compact />

      {wanted.data?.recentWindowFilling && (
        <p className={list.progress}>
          Syncing prdb updates from the last 90 days. You can browse and download
          available Videos while the sync continues.
        </p>
      )}

      {/* Nothing to narrow, until there is a list or a filter to take off it. */}
      {(total > 0 || narrowed) && (
        <div className={list.controls}>
          <SearchField apply={(value) => change({ search: value })} label="Search Wanted" value={search} />
          <select
            aria-label="Show Wanted videos"
            className={list.field}
            name="filter"
            onChange={(event) => change({ filter: event.target.value === 'All' ? null : event.target.value })}
            value={filter}
          >
            {filters.map((value) => <option key={value} value={value}>{filterLabels[value]}</option>)}
          </select>
          <select
            aria-label="Sort Wanted videos"
            className={list.field}
            name="sort"
            onChange={(event) => change({ sort: event.target.value === 'WantedDescending' ? null : event.target.value })}
            value={sort}
          >
            {sorts.map((value) => <option key={value} value={value}>{sortLabels[value]}</option>)}
          </select>
        </div>
      )}

      <ListResults
        empty={narrowed ? <>
          <strong>No Wanted videos match.</strong>
          <p><button className={list.button} onClick={() => change({ search: null, filter: null })} type="button">Clear filters</button></p>
        </> : <EmptyList feedHasRun={wanted.data?.feedHasRun === true} />}
        goTo={goTo}
        loading={<CardGridLoading />}
        of="the Wanted list"
        page={page}
        paged={(data) => data}
        query={wanted}
      >
        {(data) => <VideoGrid includeSite page={data} />}
      </ListResults>
      <VideoPreview page={wanted.data} />
    </ListPage>
  )
}

/**
 * Two empty lists that look identical and are not. One is an account with
 * nothing marked; the other is a list that has not been read yet, on an
 * installation whose key was saved a minute ago. Telling somebody there is
 * nothing on their list when it simply has not arrived is the difference
 * between a tool that is working and a tool that looks broken.
 */
function EmptyList({ feedHasRun }: { feedHasRun: boolean }) {
  return feedHasRun ? <>
    <strong>Nothing is on your Wanted list.</strong>
    <p>Mark a Video with the bookmark on its picture, here or in prdb.</p>
  </> : <>
    <strong>Your Wanted list has not been read yet.</strong>
    <p>The first sync starts automatically after your prdb key is saved.</p>
  </>
}
