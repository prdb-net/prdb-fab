import type { AccountPreferenceVerdict } from '../api/client.ts'
import { Icon } from '../ui/Icon.tsx'
import styles from './PreferenceButton.module.css'
import { usePreference, type Preference } from './toggle.ts'

/** Favourite, in words, on the page of the Site or Actor it is about. */
export function PreferenceButton({
  active,
  write,
}: {
  active: boolean
  write: (desired: boolean) => Promise<AccountPreferenceVerdict>
}) {
  const preference = usePreference(active, write)

  return (
    <span className={styles.control}>
      <button
        aria-busy={preference.pending}
        aria-pressed={active}
        className={styles.textButton}
        disabled={preference.pending}
        onClick={preference.toggle}
        type="button"
      >
        <Icon active={active} name="favourite" />
        {preference.pending ? 'Saving…' : active ? 'Unfavourite' : 'Favourite'}
      </button>
      <PreferenceProblem preference={preference} />
    </span>
  )
}

/** The same yes-or-no as a mark on a card's picture. */
export function PreferenceMark({
  icon,
  label,
  preference,
}: {
  icon: 'favourite' | 'wanted'
  label: string
  preference: Preference
}) {
  return (
    <button
      aria-busy={preference.pending}
      aria-label={label}
      aria-pressed={preference.active}
      className={styles.mark}
      disabled={preference.pending}
      onClick={preference.toggle}
      title={label}
      type="button"
    >
      <Icon active={preference.active} name={icon} />
    </button>
  )
}

export function PreferenceProblem({ preference }: { preference: Preference }) {
  if (!preference.problem) return null

  return (
    <span className={styles.problem} role="alert">
      {preference.problem}{' '}
      <button disabled={preference.pending} onClick={preference.toggle} type="button">Retry</button>
    </span>
  )
}
