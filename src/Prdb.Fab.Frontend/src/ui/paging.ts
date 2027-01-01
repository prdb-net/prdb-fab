import { useLocation, useSearchParams } from 'react-router'

/** URL input must fit the API's positive Int32 page parameter. */
export function readPage(parameters: URLSearchParams): number {
  const page = Number(parameters.get('page') ?? '1')
  return Number.isInteger(page) && page > 0 && page <= 2_147_483_647 ? page : 1
}

/**
 * Where in a list the person is, held in the address (ADR 0036).
 *
 * Every list shares two rules, and both live here: another question starts on
 * its first page, and a default stays out of the address bar, so that a plain
 * `/library` is the address its own link produces.
 */
export function useListAddress() {
  const [parameters, setParameters] = useSearchParams()
  const { pathname } = useLocation()

  return {
    parameters,
    page: readPage(parameters),
    /**
     * Asks something else. An empty value is the default and leaves the address.
     * What is only opened on the page being read keeps that page.
     */
    change(changes: Record<string, string | null>, { replace = false, keepPage = false } = {}) {
      // BrowserRouter updates history before a transition finishes rendering.
      // A second control used in that interval must keep the first change.
      if (window.location.pathname !== pathname) return
      const next = new URLSearchParams(window.location.search)
      for (const [name, value] of Object.entries(changes)) {
        if (value) next.set(name, value)
        else next.delete(name)
      }
      if (!keepPage) next.delete('page')
      setParameters(next, { replace, preventScrollReset: keepPage })
    },
    goTo(page: number) {
      const next = new URLSearchParams(parameters)
      if (page <= 1) next.delete('page')
      else next.set('page', String(page))
      setParameters(next)
      window.scrollTo({ top: 0 })
    },
  }
}

/** One of the values an address may name, or the default for anything else. */
export function choice<T extends string>(supplied: string | null, choices: readonly T[], fallback: T): T {
  return choices.find((value) => value === supplied) ?? fallback
}

/**
 * A page of anything, as the API sends it. ASP.NET Core declares an integer as
 * `integer | string`, because the web defaults accept a number written as one,
 * so the numbers are read as numbers in one place.
 */
export type Paged = { page: number | string; pageSize: number | string; total: number | string }

export function readPaged(answer: Paged) {
  const total = Number(answer.total)
  return {
    page: Number(answer.page),
    pages: Math.max(1, Math.ceil(total / Number(answer.pageSize))),
    total,
  }
}
