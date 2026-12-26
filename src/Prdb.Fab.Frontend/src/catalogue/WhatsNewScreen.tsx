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
import list from '../ui/List.module.css'
import { ListPage, ListResults } from '../ui/ListPage.tsx'
import { useListAddress } from '../ui/paging.ts'
import { VideoGrid, VideoPreview } from './ContextBrowse.tsx'
import { CardGridLoading } from './Grid.tsx'
import { arrivalsKey, whatsNewKey } from './state.ts'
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
  const cache = useQueryClient()
  const { parameters, page, change, goTo } = useListAddress()
  const latest = parameters.get('order') === 'latest'
  const favourites = parameters.get('favourites') === 'true'
  // Ready is the landing default; an explicit false keeps the broader view linkable.
  const ready = parameters.get('ready') !== 'false'
  const whole = !latest && !favourites && !ready

  const videos = useQuery<VideoPage | WhatsNewPage>({
    queryKey: whatsNewKey(page, latest, favourites, ready),
    queryFn: () => whole
      ? listWhatsNew(page)
      : listVideos('', page, ready ? 'DownloadReady' : 'All', latest ? 'ReleaseDateDescending' : 'CreatedDescending', favourites),
    placeholderData: (held) => held,
  })
  const total = Number(videos.data?.total ?? 0)

  // What is new is counted from the last time the whole list was looked at.
  // The other views leave Videos out, so they say the number and lead there.
  const arrivals = useQuery({ queryKey: arrivalsKey, queryFn: readWhatsNewArrivals, enabled: !whole })
  const seen = videos.data && !videos.isPlaceholderData && 'newCount' in videos.data ? videos.data : null
  const newCount = Number((whole ? seen?.newCount : arrivals.data?.newCount) ?? 0)

  const start = !whole && arrivals.data && !arrivals.data.started ? arrivals.data : null
  const videoId = whole && page === 1 ? seen?.checkpointVideoId : start?.newestVideoId
  const createdAt = whole && page === 1 ? seen?.checkpointCreatedAt : start?.newestCreatedAt
  useEffect(() => {
    if (videoId == null || !createdAt) return
    void observeWhatsNew(videoId, createdAt)
      .then(() => cache.invalidateQueries({ queryKey: arrivalsKey }))
      .catch(() => undefined)
  }, [cache, videoId, createdAt])

  return (
    <ListPage
      aside={newCount > 0 && (whole
        ? <span className={styles.arrivals}>{newCount.toLocaleString('en')} new across the Catalogue since your last visit</span>
        : <Link className={styles.arrivals} title="Show every Video, newest first" to="/?ready=false">
            {newCount.toLocaleString('en')} new across the Catalogue · View all
          </Link>)}
      busy={videos.isFetching}
      count={videos.data && !videos.isPlaceholderData && [
        total.toLocaleString('en'),
        ready ? 'ready to download' : total === 1 ? 'video' : 'videos',
        favourites ? 'from Favourites' : '',
      ].filter(Boolean).join(' ')}
      title="What’s new"
    >
      <div className={list.controls}>
        <div aria-label="Order" className={list.segmented} role="group">
          <button
            aria-pressed={!latest}
            onClick={() => change({ order: null })}
            title="As prdb added them, older Videos included"
            type="button"
          >
            Recently added
          </button>
          <button
            aria-pressed={latest}
            onClick={() => change({ order: 'latest' })}
            title="By release date"
            type="button"
          >
            Latest releases
          </button>
        </div>
        <div aria-label="Filters" className={list.chips} role="group">
          <button
            aria-pressed={ready}
            className={list.chip}
            onClick={() => change({ ready: ready ? 'false' : null })}
            type="button"
          >
            Ready to download
          </button>
          <button
            aria-pressed={favourites}
            className={list.chip}
            onClick={() => change({ favourites: favourites ? null : 'true' })}
            title="Videos from your favourite Sites or Actors"
            type="button"
          >
            Favourites
          </button>
        </div>
      </div>
      <ListResults
        empty={<>
          <strong>{favourites || ready ? 'No videos match these filters.' : 'Your Catalogue is on its way.'}</strong>
          <p>{favourites || ready ? 'Try a broader view to see more videos.' : 'Videos appear here as prdb syncs in the background.'}</p>
          {(favourites || ready) && (
            <button className={list.button} onClick={() => change({ favourites: null, ready: 'false' })} type="button">
              Clear filters
            </button>
          )}
        </>}
        goTo={goTo}
        loading={<CardGridLoading />}
        of="the latest videos"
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
