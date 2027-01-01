import { Link, useLocation } from 'react-router'

import { listActive, type CatalogueActivityPage, type Directory, type VideoSelection } from '../api/client.ts'
import { useGridQuery } from '../ui/gridQuery.ts'
import list from '../ui/List.module.css'
import { ListOrder, ListPage, ListResults } from '../ui/ListPage.tsx'
import { withReturn } from '../ui/navigation.tsx'
import { choice, useListAddress } from '../ui/paging.ts'
import { relativeDate, relativeTime } from '../ui/relativeDate.ts'
import styles from './ActiveScreen.module.css'
import { Artwork, CachedArtwork } from './Grid.tsx'
import { browseFilter, browseFilters, periodLabel, periods, platformChoice } from './videoChoices.ts'
import { FansFilter, FavouritesFilter, VideoFilters } from './VideoFilters.tsx'

const views = { videos: 'Videos', sites: 'Active Sites', actors: 'Active Actors' }

export function DiscoveryTabs() {
  const { parameters } = useListAddress()
  const current = parameters.get('view')
  const active = current === 'sites' || current === 'actors' ? current : 'videos'
  return (
    <nav aria-label="What’s new views" className={styles.tabs}>
      {Object.entries(views).map(([value, label]) => {
        const next = new URLSearchParams(parameters)
        next.delete('page')
        next.delete('preview')
        if (value === 'videos') {
          next.delete('view')
          next.delete('days')
          next.delete('trending')
        } else next.set('view', value)
        return (
          <Link aria-current={active === value ? 'page' : undefined} key={value} to={{ pathname: '/', search: next.toString() }}>
            {label}
          </Link>
        )
      })}
    </nav>
  )
}

export function ActiveScreen({ directory }: { directory: Directory }) {
  const location = useLocation()
  const { parameters, change } = useListAddress()
  const favourites = parameters.get('favourites') === 'true'
  const trending = parameters.get('trending') === 'true'
  const days = choice(parameters.get('days'), periods, '7')
  const date = parameters.get('order') === 'latest' ? 'Released' : 'Added'
  const platform = platformChoice(parameters)
  const filter = browseFilter(parameters)
  const selection: VideoSelection = { days, date, filter, platform }
  const query = useGridQuery({
    queryKey: ['catalogue', 'whats-new', directory, selection, favourites, trending],
    read: (page, signal) => listActive(directory, page, selection, favourites, trending, signal),
    rows: (data) => data.items,
  })
  const data = query.data
  const first = data?.first
  const through = first?.through
  const offset = first ? (Number(first.page) - 1) * Number(first.pageSize) : 0
  const order = (
    <ListOrder label="Rank by" value={trending ? 'growth' : 'count'} onChange={(value) => change({ trending: value === 'growth' ? 'true' : null })}>
      <option value="count">Most videos</option>
      <option value="growth">Trending</option>
    </ListOrder>
  )
  const noun = directory === 'actors' ? 'Actor' : 'Site'
  const narrowed = favourites || platform !== 'All' || filter !== 'All' || trending
  return (
    <ListPage
      busy={query.isFetching}
      count={data && !query.isPlaceholderData && `${data.total.toLocaleString('en')} active ${noun}${data.total === 1 ? '' : 's'}`}
      order={order}
      title="What’s new"
    >
      <DiscoveryTabs />
      <div className={styles.period}>
        <div aria-label="Period" className={list.segmented} role="group">
          {periods.map((value) => (
            <button aria-pressed={days === value} key={value} onClick={() => change({ days: value === '7' ? null : value })} type="button">
              {value === '1' ? 'Today' : `${value} days`}
            </button>
          ))}
        </div>
        <div aria-label="Count videos by" className={list.segmented} role="group">
          <button aria-pressed={date === 'Added'} onClick={() => change({ order: null })} type="button">Added to prdb</button>
          <button aria-pressed={date === 'Released'} onClick={() => change({ order: 'latest' })} type="button">Released</button>
        </div>
      </div>
      <VideoFilters choices={browseFilters} filter={filter} order={order}>
        <FansFilter platform={platform} />
        <FavouritesFilter active={favourites} title={`Only your favourite ${noun}s`} />
      </VideoFilters>
      <div className={styles.description}>
        <strong>{periodLabel(days, through)}</strong>
        <span>{trending
          ? `Ranked by extra videos compared with ${days === '1' ? 'yesterday' : `the preceding ${days} days`}. Only increases are shown.`
          : `Each video counts once per ${directory === 'actors' ? 'credited Actor' : 'Site'}. Metadata edits do not count.`}</span>
        {date === 'Released' && <span>Release dates cover locally known videos only.</span>}
        {first?.recentWindowFilling && <span role="status">The recent Catalogue is still syncing. Counts may be incomplete.</span>}
      </div>
      <ListResults
        empty={<>
          <strong>{trending ? 'No increases in this period.' : `No active ${noun}s match this selection.`}</strong>
          <p>{days === '30' ? 'Counts use the local Catalogue.' : 'Try a longer period.'}</p>
          {narrowed && (
            <button
              className={list.button}
              onClick={() => change({ favourites: null, platform: null, filter: null, ready: null, trending: null })}
              type="button"
            >Clear filters</button>
          )}
        </>}
        loading={<div className={styles.loading} />}
        of={`active ${noun}s`}
        query={query}
      >
        {(items) => (
          <ul className={styles.ranking}>
            {items.map((item, index) => (
              <ActivityRow
                key={item.prdbId}
                directory={directory}
                item={item}
                rank={offset + index + 1}
                to={withReturn(activityPath(directory, item.prdbId, selection, through), location.pathname + location.search)}
                trending={trending}
              />
            ))}
          </ul>
        )}
      </ListResults>
    </ListPage>
  )
}

// Membership of Favourites and the change in rank select rows, not Videos.
// Freeze the server's UTC end date so a link still means the same period tomorrow.
function activityPath(directory: Directory, id: string, selection: VideoSelection, through?: string) {
  const values = new URLSearchParams({ date: selection.date })
  if (selection.days) values.set('days', selection.days)
  if (through) values.set('through', through)
  if (selection.platform !== 'All') values.set('platform', selection.platform)
  if (selection.filter !== 'All') values.set('filter', selection.filter)
  return `/${directory}/${id}?${values}`
}

function ActivityRow({ directory, item, rank, to, trending }: {
  directory: Directory
  item: CatalogueActivityPage['items'][number]
  rank: number
  to: string
  trending: boolean
}) {
  const count = Number(item.videoCount)
  const previous = Number(item.previousCount)
  const days = item.dailyCounts.map(Number)
  const active = days.filter((n) => n > 0).length
  const peak = Math.max(...days, 1)
  return (
    <li>
      <Link to={to} className={styles.row}>
        <span className={styles.rank}>{rank}</span>
        <span aria-hidden="true" className={styles.artwork}>
          {directory === 'actors'
            ? <CachedArtwork path={`/api/artwork/actors/${item.prdbId}`} title={item.title} />
            : item.representativeVideoId != null && <Artwork videoId={item.representativeVideoId} title={item.title} />}
        </span>
        <span className={styles.name}>
          <strong>{item.title}</strong>
          <span className={styles.recent}>
            {item.platform && <span>{item.platform}</span>}
            {item.latestAddedAt && (
              <time dateTime={item.latestAddedAt} title={new Date(item.latestAddedAt).toLocaleString()}>
                Added {relativeTime(item.latestAddedAt)}
              </time>
            )}
            {item.latestReleaseDate && (
              <time dateTime={item.latestReleaseDate} title={item.latestReleaseDate}>
                Released {relativeDate(item.latestReleaseDate).toLowerCase()}
              </time>
            )}
          </span>
        </span>
        {days.length > 1 && (
          <span className={styles.activity}>
            <span className={styles.bars} role="img" aria-label={`Daily videos, oldest first: ${days.join(', ')}`}>
              {days.map((n, index) => (
                <span key={index} data-empty={n === 0 || undefined} title={`${n} videos`} style={{ height: `${100 * n / peak}%` }} />
              ))}
            </span>
            <span>{active} active {active === 1 ? 'day' : 'days'}</span>
          </span>
        )}
        <span className={styles.count}>
          <strong>{count.toLocaleString('en')} {count === 1 ? 'video' : 'videos'}</strong>
          {trending && <span>+{(count - previous).toLocaleString('en')} · was {previous.toLocaleString('en')}</span>}
        </span>
        <span aria-hidden="true" className={styles.arrow}>›</span>
      </Link>
    </li>
  )
}
