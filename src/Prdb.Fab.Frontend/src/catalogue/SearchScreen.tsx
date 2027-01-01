import { listVideos, type CatalogueVideoFilter, type CatalogueVideoSort } from '../api/client.ts'
import { useGridQuery } from '../ui/gridQuery.ts'
import list from '../ui/List.module.css'
import { ListOrder, ListPage } from '../ui/ListPage.tsx'
import { choice, useListAddress } from '../ui/paging.ts'
import { SearchField } from '../ui/SearchField.tsx'
import { VideoResults } from './ContextBrowse.tsx'
import { filterLabels, platformChoice, quickFilters } from './videoChoices.ts'
import { FansFilter, FavouritesFilter, VideoFilters } from './VideoFilters.tsx'

const filters: readonly CatalogueVideoFilter[] = [
  ...quickFilters,
  'DownloadReady',
  'NeedsSearch',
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
  CreatedDescending: 'Recently added',
  TitleAscending: 'Title, A–Z',
  TitleDescending: 'Title, Z–A',
}

/**
 * Every Video the Catalogue knows. It starts with all of them: somebody who
 * types a title is asking whether it is here, and a Video left out because it
 * cannot be downloaded yet reads as one that does not exist.
 */
export function SearchScreen() {
  const { parameters, change } = useListAddress()
  const search = parameters.get('search') ?? ''
  const favourites = parameters.get('favourites') === 'true'
  const platform = platformChoice(parameters)
  const filter = choice(parameters.get('filter'), filters, 'All')
  const availableSorts = search ? (['Relevance', ...sorts] as const) : sorts
  const defaultSort = search ? 'Relevance' : 'ReleaseDateDescending'
  const sort = choice(parameters.get('sort'), availableSorts, defaultSort)
  const videos = useGridQuery({
    queryKey: ['catalogue', 'videos', search, filter, sort, favourites, platform],
    read: (page, signal) => listVideos(search, page, filter, sort, favourites, platform, signal),
    rows: (data) => data.videos,
  })
  const total = Number(videos.data?.total ?? 0)

  const order = (
    <ListOrder label="Sort videos" value={sort} onChange={(value) => change({ sort: value === defaultSort ? null : value })}>
      {availableSorts.map((value) => <option key={value} value={value}>{sortLabels[value]}</option>)}
    </ListOrder>
  )

  return (
    <ListPage
      order={order}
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
      </div>
      <VideoFilters choices={filters} filter={filter} order={order}>
        <FansFilter platform={platform} />
        <FavouritesFilter active={favourites} />
      </VideoFilters>
      <VideoResults includeSite
        keepCard={filter === 'DownloadReady' || filter === 'Available'}
        empty={<>
          <strong>No videos found.</strong>
          <p>{platform !== 'All' ? 'Try another platform or clear the filters.' : favourites ? 'No matching videos from your favourite Sites or Actors.' : filter === 'All'
            ? 'Nothing in the local Catalogue has this title. Videos appear here as prdb syncs.'
            : `Nothing here is “${filterLabels[filter]}”.`}</p>
          {(filter !== 'All' || favourites || platform !== 'All') && (
            <button className={list.button} onClick={() => change({ filter: null, favourites: null, platform: null })} type="button">Clear filters</button>
          )}
        </>}
        of="the Catalogue"
        query={videos}
      />
    </ListPage>
  )
}
