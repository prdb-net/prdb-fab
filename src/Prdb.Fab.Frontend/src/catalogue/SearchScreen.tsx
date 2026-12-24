import { useQuery } from '@tanstack/react-query'

import { listVideos, type CatalogueVideoFilter, type CatalogueVideoSort } from '../api/client.ts'
import list from '../ui/List.module.css'
import { ListPage, ListResults } from '../ui/ListPage.tsx'
import { choice, useListAddress } from '../ui/paging.ts'
import { SearchField } from '../ui/SearchField.tsx'
import { VideoGrid, VideoPreview } from './ContextBrowse.tsx'
import { CardGridLoading } from './Grid.tsx'
import { filterLabels } from './videoChoices.ts'

const filters: readonly CatalogueVideoFilter[] = [
  'All',
  'DownloadReady',
  'NeedsSearch',
  'Available',
  'Outstanding',
  'Held',
  'Wanted',
]

const sorts: readonly CatalogueVideoSort[] = [
  'ReleaseDateDescending',
  'ReleaseDateAscending',
  'CreatedDescending',
  'TitleAscending',
  'TitleDescending',
]

const sortLabels: Record<CatalogueVideoSort, string> = {
  Relevance: 'Best title match',
  ReleaseDateDescending: 'Newest release',
  ReleaseDateAscending: 'Oldest release',
  CreatedDescending: 'Recently added to prdb',
  TitleAscending: 'Title, A–Z',
  TitleDescending: 'Title, Z–A',
}

/**
 * Every Video the Catalogue knows. It starts with all of them: somebody who
 * types a title is asking whether it is here, and a Video left out because it
 * cannot be downloaded yet reads as one that does not exist.
 */
export function SearchScreen() {
  const { parameters, page, change, goTo } = useListAddress()
  const search = parameters.get('search') ?? ''
  const filter = choice(parameters.get('filter'), filters, 'All')
  const availableSorts = search ? (['Relevance', ...sorts] as const) : sorts
  const defaultSort = search ? 'Relevance' : 'ReleaseDateDescending'
  const sort = choice(parameters.get('sort'), availableSorts, defaultSort)
  const videos = useQuery({
    queryKey: ['catalogue', 'videos', search, filter, sort, page],
    queryFn: () => listVideos(search, page, filter, sort),
    placeholderData: (held) => held,
  })
  const total = Number(videos.data?.total ?? 0)

  return (
    <ListPage
      busy={videos.isFetching}
      count={videos.data && `${total.toLocaleString('en')} ${total === 1 ? 'video' : 'videos'}`}
      title="Search"
    >
      <div className={list.controls}>
        <SearchField
          // A sort by relevance means nothing once there is nothing to be relevant to.
          apply={(value) => change({ search: value, sort: value ? parameters.get('sort') : sort === 'Relevance' ? null : sort })}
          label="Search video titles"
          value={search}
        />
        <select
          aria-label="Show videos"
          className={list.field}
          name="filter"
          onChange={(event) => change({ filter: event.target.value === 'All' ? null : event.target.value })}
          value={filter}
        >
          {filters.map((value) => <option key={value} value={value}>{filterLabels[value]}</option>)}
        </select>
        <select
          aria-label="Sort videos"
          className={list.field}
          name="sort"
          onChange={(event) => change({ sort: event.target.value === defaultSort ? null : event.target.value })}
          value={sort}
        >
          {availableSorts.map((value) => <option key={value} value={value}>{sortLabels[value]}</option>)}
        </select>
      </div>
      <ListResults
        empty={<>
          <strong>No videos found.</strong>
          <p>{filter === 'All'
            ? 'Nothing in the local Catalogue has this title. Videos appear here as prdb syncs.'
            : `Nothing here is “${filterLabels[filter]}”.`}</p>
          {filter !== 'All' && (
            <button className={list.button} onClick={() => change({ filter: null })} type="button">Show all videos</button>
          )}
        </>}
        goTo={goTo}
        loading={<CardGridLoading />}
        of="the Catalogue"
        page={page}
        paged={(data) => data}
        query={videos}
      >
        {(data) => <VideoGrid includeSite page={data} />}
      </ListResults>
      <VideoPreview page={videos.data} />
    </ListPage>
  )
}
