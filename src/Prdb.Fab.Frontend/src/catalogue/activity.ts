import { createContext, useCallback, useEffect, useRef, useState } from 'react'
import { useQuery, useQueryClient, type InfiniteData, type QueryClient } from '@tanstack/react-query'
import { useSearchParams } from 'react-router'

import { readVideoActivity, type DownloadVerdict, type VideoActivity, type VideoCard, type VideoPreview } from '../api/client.ts'

export const activityKey = ['video-activity'] as const
export const StartedDownload = createContext<{
  keepCard: boolean
  remember: (video: VideoCard) => void
}>({ keepCard: false, remember: () => {} })

/** Back can restore a cached list before even the first local read finishes.
 * Update every copy of this Video, including an exact choice from Releases. */
export function cacheDownload(cache: QueryClient, prdbId: string, answer: DownloadVerdict) {
  const status = {
    activeDownloadId: answer.downloadId,
    activeDownloadState: answer.state ?? 'Outstanding',
    activeSubmissionState: answer.submissionState,
    downloadPercent: null,
    downloadProblem: null,
    outstanding: answer.state === 'Outstanding',
  }
  const matches = (video: VideoCard) => video.prdbId === prdbId
  const update = (video: VideoCard) => matches(video) ? { ...video, ...status } : video
  cache.setQueryData<VideoPreview>(['catalogue', 'preview', prdbId], (preview) =>
    preview && { ...preview, video: update(preview.video) })
  cache.setQueriesData<InfiniteData<{ videos?: VideoCard[] }>>({
    queryKey: ['catalogue'],
    predicate: (query) => query.queryKey.at(-2) === 'grid',
  }, (data) => {
    if (!data?.pages.some((page) => page.videos?.some(matches))) return
    const pages = data.pages.map((page) => page.videos?.some(matches)
      ? { ...page, videos: page.videos.map(update) }
      : page)
    return { ...data, pages }
  })
  return status
}

export type DownloadStatus = Pick<VideoCard, 'activeDownloadId' | 'activeDownloadState' | 'activeSubmissionState' | 'downloadPercent'>

export function downloadLabel(video: DownloadStatus) {
  if (!video.activeDownloadId) return null
  if (video.activeDownloadState === 'Completed' || video.activeDownloadState === 'Collected') return 'Processing'
  switch (video.activeSubmissionState) {
    case 'Pending': return 'Queued'
    case 'Submitting': return 'Submitting'
    case 'Unknown': return 'Unconfirmed'
    default: return video.downloadPercent == null ? 'Downloading' : `Downloading ${video.downloadPercent}%`
  }
}

/** Only the cards in view and the open Preview need live local reads. Scrolling
 * through hundreds of Videos must not turn a poll into hundreds of requests. */
export function useGridActivity(items: readonly unknown[]) {
  const cache = useQueryClient()
  const grid = useRef<HTMLDivElement>(null)
  const [parameters] = useSearchParams()
  const preview = parameters.get('preview')?.match(/^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i)?.[0]
  const [visible, setVisible] = useState<string[]>([])
  const [states, setStates] = useState(() => new Map<string, VideoActivity>())
  useEffect(() => {
    const root = grid.current
    if (!root) return
    const cards = root.querySelectorAll<HTMLElement>('[data-video]')
    if (!cards.length) {
      setVisible([])
      return
    }
    if (typeof IntersectionObserver === 'undefined') {
      const update = () => setVisible(Array.from(cards).filter((card) => {
        const bounds = card.getBoundingClientRect()
        return bounds.bottom > 0 && bounds.top < window.innerHeight
      }).map((card) => card.dataset.video!))
      update()
      let timer: number
      const onScroll = () => {
        window.clearTimeout(timer)
        timer = window.setTimeout(update, 200)
      }
      window.addEventListener('scroll', onScroll, { passive: true })
      return () => {
        window.removeEventListener('scroll', onScroll)
        window.clearTimeout(timer)
      }
    }
    const ids = new Set<string>()
    let timer: number
    const observer = new IntersectionObserver((entries) => {
      for (const entry of entries) {
        const id = (entry.target as HTMLElement).dataset.video!
        if (entry.isIntersecting) ids.add(id)
        else ids.delete(id)
      }
      window.clearTimeout(timer)
      timer = window.setTimeout(() => setVisible([...ids].sort()), 200)
    })
    cards.forEach((card) => observer.observe(card))
    return () => {
      observer.disconnect()
      window.clearTimeout(timer)
    }
  }, [items])

  const ids = preview ? [preview, ...visible.filter((id) => id !== preview)] : visible
  const activity = useQuery({
    queryKey: [...activityKey, ids],
    enabled: ids.length > 0,
    queryFn: async ({ signal }) => {
      const updates: VideoActivity[] = []
      for (let index = 0; index < ids.length; index += 48) {
        updates.push(...await readVideoActivity(ids.slice(index, index + 48), signal))
      }
      return updates
    },
    gcTime: 0,
    refetchOnWindowFocus: true,
    refetchInterval: (query) => query.state.data?.some((row) => row.activeDownloadId) ? 5000 : 20_000,
  })

  // Keep the last confirmed state when the viewport changes or a read fails.
  // A separate cache entry for every possible viewport would go stale on Back.
  useEffect(() => {
    const rows = activity.data
    if (!rows) return
    setStates((previous) => {
      if (rows.every((row) => previous.get(row.prdbId) === row)) return previous
      const next = new Map(previous)
      for (const row of rows) next.set(row.prdbId, row)
      return next
    })
  }, [activity.data, activity.dataUpdatedAt])

  const mark = useCallback((video: VideoCard) => {
    // An older read already in flight must not put Download back on the card.
    void cache.cancelQueries({ queryKey: activityKey })
    setStates((previous) => new Map(previous).set(video.prdbId, {
      prdbId: video.prdbId,
      wanted: video.wanted,
      wantedSyncPending: video.wantedSyncPending,
      wantedSyncFailure: video.wantedSyncFailure ?? null,
      heldQualities: video.heldQualities ?? [],
      activeDownloadId: video.activeDownloadId ?? null,
      activeDownloadState: video.activeDownloadState ?? null,
      activeSubmissionState: video.activeSubmissionState ?? null,
      downloadPercent: video.downloadPercent ?? null,
      downloadProblem: video.downloadProblem ?? null,
      downloadReady: video.downloadReady ?? false,
      availability: video.availability ?? 'NoIdentifiedRelease',
      bestAvailableQuality: video.bestAvailableQuality ?? null,
    }))
  }, [cache])
  return { grid, states, mark }
}
