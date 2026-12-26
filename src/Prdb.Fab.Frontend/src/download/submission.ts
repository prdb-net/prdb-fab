import type { DownloadPage } from '../api/client.ts'

/** One Outstanding Download can still be waiting for its first submission. */
export function submissionLabel(download: Pick<DownloadPage['downloads'][number], 'submissionState' | 'lastSabnzbdStatus'>) {
  switch (download.submissionState) {
    case 'Pending': return 'Queued for submission'
    case 'Submitting': return 'Submitting'
    case 'Unknown': return 'Submission unconfirmed'
    default: return download.lastSabnzbdStatus || 'Awaiting SABnzbd status'
  }
}
