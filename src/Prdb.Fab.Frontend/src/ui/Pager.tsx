import { useState } from 'react'

import styles from './List.module.css'

/** The way through a list: one step either side, or straight to a page. */
export function Pager({
  page,
  pages,
  busy = false,
  goTo,
}: {
  page: number
  pages: number
  /** While another page is being read, a second press would ask for a third. */
  busy?: boolean
  goTo: (page: number) => void
}) {
  if (pages <= 1 || page > pages) return null

  return (
    <nav aria-label="Pages" className={styles.pager}>
      <button className={styles.button} disabled={busy || page <= 1} onClick={() => goTo(page - 1)} type="button">
        Previous
      </button>
      <PageJump goTo={goTo} key={page} page={page} pages={pages} />
      <button className={styles.button} disabled={busy || page >= pages} onClick={() => goTo(page + 1)} type="button">
        Next
      </button>
    </nav>
  )
}

function PageJump({ page, pages, goTo }: { page: number; pages: number; goTo: (page: number) => void }) {
  const [typed, setTyped] = useState(String(page))
  const wanted = Math.min(Math.max(Math.trunc(Number(typed)), 1), pages)
  const elsewhere = typed.trim() !== '' && Number.isFinite(wanted) && wanted !== page

  return (
    <form
      className={styles.jump}
      onSubmit={(event) => {
        event.preventDefault()
        if (elsewhere) goTo(wanted)
        else setTyped(String(page))
      }}
    >
      <label>
        Page{' '}
        <input
          className={styles.field}
          inputMode="numeric"
          name="page"
          onChange={(event) => setTyped(event.target.value.replace(/\D/g, ''))}
          onFocus={(event) => event.target.select()}
          style={{ width: `calc(${String(pages).length}ch + 1.75rem)` }}
          type="text"
          value={typed}
        />
      </label>
      <span>of {pages.toLocaleString('en')}</span>
      {elsewhere && <button className={styles.button} type="submit">Go</button>}
    </form>
  )
}
