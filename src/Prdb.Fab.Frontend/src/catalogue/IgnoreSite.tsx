import { useState } from 'react'

import { setIgnoredSite } from '../api/client.ts'
import { ConfirmationDialog } from '../ui/ConfirmationDialog.tsx'
import { Icon } from '../ui/Icon.tsx'
import styles from './PreferenceButton.module.css'
import { PreferenceProblem } from './PreferenceButton.tsx'
import { usePreference } from './toggle.ts'

interface Site {
  prdbId: string
  title: string
}

/** Ignoring also lets go of Downloads, and Releases say why they are not fetched. */
const alsoStale = ['downloads', 'releases'] as const

/**
 * Ignoring a Site, asked first (ADR 0070): prdb takes its Favourite and its
 * Wanted Videos away in the same step, and unignoring brings neither back.
 */
export function IgnoreSiteDialog({ site, onClose }: { site: Site; onClose: () => void }) {
  const ignored = usePreference(false, (desired) => setIgnoredSite(site.prdbId, desired), alsoStale)

  return (
    <ConfirmationDialog
      busy={ignored.pending}
      confirmLabel={ignored.pending ? 'Ignoring…' : 'Ignore Site'}
      onCancel={onClose}
      onConfirm={() => ignored.toggleThen(onClose)}
      title={`Ignore ${site.title}?`}
    >
      <p>Its Videos are no longer offered here or in prdb, and none of them is downloaded automatically.</p>
      <p>
        If the Site is a Favourite, that is removed, and so are its Videos on your Wanted list. Unignoring the
        Site later does not bring them back. Automatic Downloads that are not finished are no longer followed.
        Your Library and the Downloads you started yourself stay.
      </p>
      {ignored.problem && <p className={styles.problem} role="alert">{ignored.problem}</p>}
    </ConfirmationDialog>
  )
}

/** Both directions, in words. Only the one that loses something asks first. */
export function IgnoreSiteButton({ site, ignored }: { site: Site; ignored: boolean }) {
  const [asking, setAsking] = useState(false)
  const unignore = usePreference(true, (desired) => setIgnoredSite(site.prdbId, desired), alsoStale)

  return (
    <span className={styles.control}>
      <button
        aria-busy={unignore.pending}
        aria-label={`${ignored ? 'Unignore' : 'Ignore'} ${site.title}`}
        className={styles.textButton}
        disabled={unignore.pending}
        onClick={ignored ? unignore.toggle : () => setAsking(true)}
        type="button"
      >
        <Icon name="ignored" />
        {unignore.pending ? 'Saving…' : ignored ? 'Unignore' : 'Ignore'}
      </button>
      {ignored && <PreferenceProblem preference={unignore} />}
      {asking && <IgnoreSiteDialog onClose={() => setAsking(false)} site={site} />}
    </span>
  )
}
