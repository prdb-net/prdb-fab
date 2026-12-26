import { createContext, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { createPortal } from 'react-dom'
import { Link } from 'react-router'

import type { DownloadVerdict } from '../api/client.ts'
import { withReturn } from '../ui/navigation.tsx'
import styles from './DownloadFeedback.module.css'

const messages = {
  Pending: 'Queued for submission to SABnzbd.',
  Submitted: 'Accepted by SABnzbd.',
  SubmissionUnknown: 'SABnzbd did not confirm submission. Check the Download before trying again.',
}

export function recorded(outcome: DownloadVerdict['outcome']): outcome is keyof typeof messages {
  return Object.hasOwn(messages, outcome)
}

type Notice = { id: string; title: string; outcome: keyof typeof messages; from: string }
type Feedback = {
  notify: (notice: Notice) => void
  placeInPreview: (element: HTMLDivElement | null) => void
}
const FeedbackContext = createContext<Feedback | null>(null)

export function useDownloadFeedback() {
  return useContext(FeedbackContext)!
}

/** A ready-only grid can lose its last card on submission. Keep the receipt
 * outside that grid and inside the focus trap while a preview is open. */
export function DownloadFeedback({ children }: { children: ReactNode }) {
  const [notices, setNotices] = useState<Notice[]>([])
  const [preview, placeInPreview] = useState<HTMLDivElement | null>(null)
  const actions = useMemo<Feedback>(() => ({
    notify: (notice) => setNotices((held) => [...held.filter((n) => n.id !== notice.id), notice]),
    placeInPreview,
  }), [])
  const list = (
    <div aria-live="polite" aria-relevant="additions" className={preview ? styles.inline : styles.floating}>
      {notices.map((notice) => (
        <Receipt key={notice.id} notice={notice} remove={setNotices} />
      ))}
    </div>
  )
  return (
    <FeedbackContext value={actions}>
      {children}
      {preview ? createPortal(list, preview) : list}
    </FeedbackContext>
  )
}

function Receipt({ notice, remove }: {
  notice: Notice
  remove: React.Dispatch<React.SetStateAction<Notice[]>>
}) {
  const [paused, setPaused] = useState(false)
  const { id, title, outcome, from } = notice
  const unknown = outcome === 'SubmissionUnknown'
  useEffect(() => {
    if (paused || unknown) return
    const timer = setTimeout(() => remove((held) => held.filter((n) => n.id !== id)), 9000)
    return () => clearTimeout(timer)
  }, [id, paused, remove, unknown])
  const dismiss = () => remove((held) => held.filter((n) => n.id !== id))
  return (
    <div
      className={`${styles.receipt} ${unknown ? styles.unknown : ''}`}
      onBlur={(event) => { if (!event.currentTarget.contains(event.relatedTarget)) setPaused(false) }}
      onFocus={() => setPaused(true)}
      onPointerEnter={(event) => { if (event.pointerType === 'mouse') setPaused(true) }}
      onPointerLeave={(event) => { if (!event.currentTarget.contains(document.activeElement)) setPaused(false) }}
    >
      <div>
        <strong title={title}>{title}</strong>
        <p>{messages[outcome]}</p>
        <Link onClick={dismiss} to={withReturn(`/downloads/${id}`, from)}>View Download</Link>
      </div>
      <button aria-label="Dismiss download notification" onClick={dismiss} type="button">×</button>
    </div>
  )
}
