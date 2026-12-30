import { useEffect, useRef, useState } from 'react'

import styles from './List.module.css'

/**
 * The one search field of every list. It asks when it is submitted; `live`
 * asks while it is typed into, for a list small enough to be read that often.
 */
export function SearchField({
  value,
  label,
  placeholder = `${label}…`,
  live = false,
  apply,
}: {
  value: string
  label: string
  placeholder?: string
  live?: boolean
  apply: (value: string) => void
}) {
  const [typed, setTyped] = useState(value)
  const latest = useRef(apply)
  useEffect(() => { latest.current = apply })
  // A live search comes back trimmed. The space before the next word stays.
  useEffect(() => setTyped((held) => held.trim() === value ? held : value), [value])
  useEffect(() => {
    if (!live || typed.trim() === value) return
    const timeout = window.setTimeout(() => latest.current(typed.trim()), 250)
    return () => window.clearTimeout(timeout)
  }, [live, typed, value])

  return (
    <form
      className={styles.search}
      onSubmit={(event) => {
        event.preventDefault()
        apply(typed.trim())
      }}
      role="search"
    >
      <input
        aria-label={label}
        autoComplete="off"
        className={styles.field}
        name="search"
        onChange={(event) => setTyped(event.target.value)}
        placeholder={placeholder}
        type="search"
        value={typed}
      />
      {!live && <button className={`${styles.button} ${styles.submit}`} type="submit">Search</button>}
      {value && (
        <button className={styles.button} onClick={() => { setTyped(''); apply('') }} type="button">
          Clear
        </button>
      )}
    </form>
  )
}
