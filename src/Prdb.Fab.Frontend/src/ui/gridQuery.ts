import { keepPreviousData, useInfiniteQuery, useQueryClient, type InfiniteData, type QueryKey } from '@tanstack/react-query'
import { useSearchParams } from 'react-router'

import { readPage, readPaged, type Paged } from './paging.ts'

/** One continuous grid over the API's bounded, numbered reads (ADR 0040). */
export type GridData<T, Row> = {
  first: T
  items: Row[]
  starts: { index: number; page: number }[]
  page: number
  pages: number
  total: number
}

export function nextPage(answer: Paged, requested: number, count: number) {
  const { page, pages } = readPaged(answer)
  // An empty or repeated response must not leave the observer in a fetch loop.
  return count > 0 && page === requested && page < pages ? page + 1 : undefined
}

type Identified = { id: string | number } | { prdbId: string }

/** Sync can insert a row ahead of the offset between two reads. Keep one card and one Preview stop. */
export function gridData<T extends Paged, Row extends Identified>(pages: T[], rows: (answer: T) => Row[]): GridData<T, Row> {
  const seen = new Set<string>()
  const starts: GridData<T, Row>['starts'] = []
  const items: Row[] = []
  for (const batch of pages) {
    const index = items.length
    for (const row of rows(batch)) {
      const key = 'prdbId' in row ? row.prdbId : String(row.id)
      if (seen.has(key)) continue
      seen.add(key)
      items.push(row)
    }
    if (index < items.length) starts.push({ index, page: Number(batch.page) })
  }
  const first = pages[0]
  return { first, items, starts, ...readPaged(pages[pages.length - 1]), page: Number(first.page) }
}

export function useGridQuery<T extends Paged, Row extends Identified>({
  queryKey,
  read,
  rows,
  refresh,
}: {
  queryKey: QueryKey
  read: (page: number, signal: AbortSignal) => Promise<T>
  rows: (answer: T) => Row[]
  refresh?: (first: T) => number | false
}) {
  const [parameters] = useSearchParams()
  const page = readPage(parameters)
  const cache = useQueryClient()
  // A shared address can open straight at page 400. Returning to a warm grid
  // instead needs all its preceding rows so scroll restoration has room.
  const key = [...queryKey, 'grid']
  const cached = cache.getQueriesData<InfiniteData<T, number>>({ queryKey: key })
  // A deep link and a visit starting at the top can overlap. Stay in the
  // longest loaded list when the reader reaches the deep link again. A refresh
  // can also leave a list with fewer pages than the address still names. That
  // list keeps its reader, and the position in the address follows it.
  const start = cached.reduce((earliest, [, data]) => {
    if (!data?.pages.length) return earliest
    const last = data.pageParams[data.pageParams.length - 1]
    const tail = data.pages[data.pages.length - 1]
    const count = rows(tail).length
    const endsBefore = last < page && count > 0 && nextPage(tail, last, count) === undefined
    return endsBefore || data.pageParams.includes(page) ? Math.min(earliest, data.pageParams[0]) : earliest
  }, page)

  return useInfiniteQuery({
    queryKey: [...key, start],
    initialPageParam: start,
    queryFn: ({ pageParam, signal }) => read(pageParam, signal),
    getNextPageParam: (last, _, requested) => nextPage(last, requested, rows(last).length),
    placeholderData: keepPreviousData,
    staleTime: 30_000,
    refetchInterval: (query) => {
      const first = query.state.data?.pages[0]
      return first && refresh ? refresh(first) : false
    },
    select: ({ pages }) => gridData(pages, rows),
  })
}
