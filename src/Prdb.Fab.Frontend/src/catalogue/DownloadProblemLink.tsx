import { Link } from 'react-router'

import type { VideoCard } from '../api/client.ts'
import { withReturn } from '../ui/navigation.tsx'
import styles from './Grid.module.css'

type Problem = NonNullable<VideoCard['downloadProblem']>
const failures: Record<NonNullable<Problem['cause']>, string> = {
  Rejected: 'Download rejected',
  Failed: 'Download failed',
  Unusable: 'Unusable download',
  Vanished: 'Missing from SABnzbd',
  Empty: 'No video found',
  Abandoned: 'Tracking stopped',
}
const reasons: Record<NonNullable<Problem['reason']>, string> = {
  IdenticalFile: 'Identical file',
  UnreadableQuality: 'Unreadable quality',
  Unidentified: 'Check match',
  Duplicate: 'Duplicate',
  EntryMissing: 'Missing Library copy',
}

/** A separate focusable link leaves the artwork free to open the Preview. */
export function DownloadProblemLink({ problem, returnTo, title }: {
  problem: VideoCard['downloadProblem']
  returnTo: string
  title: string
}) {
  if (!problem) return null
  const { downloadId, cause, reviewEntryId, reason } = problem
  if (!reviewEntryId && !downloadId) return null
  const path = reviewEntryId
    ? `/review-queue?file=${reviewEntryId}&entry=${reviewEntryId}`
    : `/downloads/${downloadId}`
  const label = reviewEntryId
    ? reason ? `Review · ${reasons[reason]}` : 'Review file'
    : cause ? failures[cause] : 'Download failed'
  return (
    <Link
      aria-label={`${label} for ${title}`}
      className={styles.downloadProblem}
      title={reviewEntryId ? 'Open this file in the Review queue' : 'View Download details'}
      to={withReturn(path, returnTo)}
    >
      {label} <span aria-hidden="true">→</span>
    </Link>
  )
}
