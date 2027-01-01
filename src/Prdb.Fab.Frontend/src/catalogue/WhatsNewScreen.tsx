import { useEffect } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from 'react-router'

import {
  listVideos,
  listWhatsNew,
  observeWhatsNew,
  readWhatsNewArrivals,
  type VideoPage,
  type WhatsNewPage,
} from '../api/client.ts'
import { useGridQuery } from '../ui/gridQuery.ts'
import list from '../ui/List.module.css'
import { ListOrder, ListPage } from '../ui/ListPage.tsx'
import { useListAddress } from '../ui/paging.ts'
import { ActiveScreen, DiscoveryTabs } from './ActiveScreen.tsx'
import { VideoResults } from './ContextBrowse.tsx'
import { arrivalsKey, whatsNewKey } from './state.ts'
import { browseFilter, browseFilters, platformChoice } from './videoChoices.ts'
import { FansFilter, FavouritesFilter, VideoFilters } from './VideoFilters.tsx'
import styles from './WhatsNewScreen.module.css'

/**
 * What's New, and the landing page. ADR 0013 calls it that and it is what the
 * catalogue exists for: an installation that has finished setting up lands here
 * and sees what prdb has published, without having pressed anything.
 *
 * It makes no request to prdb. The catalogue is what the sync routines keep
 * current, and this is one query over it — so a reload costs no request and
 * spends no budget, which is ADR 0018's rule that refreshing never causes work.
 */
export function WhatsNewScreen() {
  const { parameters } = useListAddress()
  const view = parameters.get('view')
  return view === 'sites' || view === 'actors' ? <ActiveScreen key={view} directory={view} /> : <NewVideos />
}

function NewVideos() {
  const cache = useQueryClient()
  const { parameters, change } = useListAddress()
  const latest = parameters.get('order') === 'latest'
  const favourites = parameters.get('favourites') === 'true'
  const filter = browseFilter(parameters)
  const platform = platformChoice(parameters)
  const narrowed = favourites || filter !== 'All' || platform !== 'All'
  const whole = !latest && !narrowed

  const videos = useGridQuery({
    queryKey: whatsNewKey(latest, favourites, filter, platform),
    read: (page, signal): Promise<VideoPage | WhatsNewPage> => whole
      ? listWhatsNew(page, signal)
      : listVideos('', page, filter, latest ? 'ReleaseDateDescending' : 'CreatedDescending', favourites, platform, signal),
    rows: (data) => data.videos,
  })
  const total = Number(videos.data?.total ?? 0)

  // What is new is counted from the last time the whole list was looked at.
  // The other views leave Videos out, so they say the number and lead there.
  const arrivals = useQuery({ queryKey: arrivalsKey, queryFn: readWhatsNewArrivals, enabled: !whole })
  const first = videos.data?.first
  const seen = first && !videos.isPlaceholderData && 'newCount' in first ? first : null
  const newCount = Number((whole ? seen?.newCount : arrivals.data?.newCount) ?? 0)

  const start = !whole && arrivals.data && !arrivals.data.started ? arrivals.data : null
  const videoId = seen?.checkpointVideoId ?? start?.newestVideoId
  const createdAt = seen?.checkpointCreatedAt ?? start?.newestCreatedAt
  useEffect(() => {
    if (videoId == null || !createdAt) return
    void observeWhatsNew(videoId, createdAt)
      .then(() => cache.invalidateQueries({ queryKey: arrivalsKey }))
      .catch(() => undefined)
  }, [cache, videoId, createdAt])

  const order = (compact = false) => (
    <ListOrder label="Order" value={latest ? 'latest' : 'added'} onChange={(value) => change({ order: value === 'latest' ? 'latest' : null })}>
      <option value="added">{compact ? 'Date added' : 'Recently added'}</option>
      <option value="latest">{compact ? 'Release date' : 'Latest releases'}</option>
    </ListOrder>
  )

  return (
    <ListPage
      order={order()}
      aside={newCount > 0 && (whole
        ? <span className={styles.arrivals}>{newCount.toLocaleString('en')} new since your last visit</span>
        : <Link className={styles.arrivals} title="Show every Video, newest first" to="/">
            {newCount.toLocaleString('en')} new · View all
          </Link>)}
      busy={videos.isFetching}
      count={videos.data && !videos.isPlaceholderData && [
        total.toLocaleString('en'),
        filter === 'DownloadReady' ? 'ready to download' : total === 1 ? 'video' : 'videos',
        favourites ? 'from Favourites' : '',
      ].filter(Boolean).join(' ')}
      title="What’s new"
    >
      <DiscoveryTabs />
      <VideoFilters choices={browseFilters} filter={filter} order={order(true)}>
        <FansFilter platform={platform} />
        <FavouritesFilter active={favourites} />
      </VideoFilters>
      <VideoResults includeSite
        keepCard={filter === 'DownloadReady' || filter === 'Available'}
        empty={<>
          <strong>{narrowed ? 'No videos match these filters.' : 'Your Catalogue is on its way.'}</strong>
          <p>{narrowed ? 'Try a broader view to see more videos.' : 'Videos appear here as prdb syncs in the background.'}</p>
          {narrowed && (
            <button className={list.button} onClick={() => change({ favourites: null, ready: null, filter: null, platform: null })} type="button">
              Clear filters
            </button>
          )}
        </>}
        of="the latest videos"
        query={videos}
      />
    </ListPage>
  )
}
