import { useQuery } from '@tanstack/react-query'
import { Link, useLocation } from 'react-router'

import {
  readAutopilot,
  readConnections,
  readDownloadSettings,
  readIdentificationSettings,
  readLibrarySettings,
  readNotificationSettings,
  readPublications,
  readReportingSettings,
  readStatus,
  type PublicationProgressState,
  type ReportingSettingsState,
} from '../api/client.ts'
import { connectionsKey } from '../onboarding/state.ts'
import { autopilotPhase, customRules } from './automationState.ts'
import { exportSummary } from './backupActivity.ts'
import { sections, settingsSearch, type SettingsRoute } from './sections.ts'
import { SettingsIcon } from './SettingsIcon.tsx'
import styles from './Settings.module.css'

// Keep every destination available even when a particular read fails.
function describe<T>(query: { data?: T; isError: boolean }, label: (value: T) => string) {
  if (query.isError) return 'Status unavailable · Open to check'
  return query.data ? label(query.data) : 'Reading…'
}

export function SettingsScreen() {
  const search = settingsSearch(useLocation().search)
  const connections = useQuery({ queryKey: connectionsKey, queryFn: readConnections })
  const autopilot = useQuery({ queryKey: ['autopilot'], queryFn: readAutopilot, refetchInterval: 10000 })
  const identification = useQuery({ queryKey: ['identification-settings'], queryFn: readIdentificationSettings })
  const downloads = useQuery({ queryKey: ['download-settings'], queryFn: readDownloadSettings })
  const library = useQuery({ queryKey: ['library-settings'], queryFn: readLibrarySettings })
  const reporting = useQuery({ queryKey: ['reporting-settings'], queryFn: readReportingSettings })
  const publications = useQuery({ queryKey: ['publications'], queryFn: readPublications })
  const notifications = useQuery({ queryKey: ['notification-settings'], queryFn: readNotificationSettings })
  const status = useQuery({ queryKey: ['status'], queryFn: readStatus })

  const summaries: Record<SettingsRoute, string> = {
    '/settings/connections/prdb': describe(connections, (state) =>
      !state.prdbConfigured ? 'Not configured' : state.prdbLastCheckOutcome && state.prdbLastCheckOutcome !== 'Saved'
        ? 'Key stored · Last check failed' : 'API key stored'),
    '/settings/connections/sabnzbd': describe(connections, (state) =>
      state.sabnzbdConfigured ? ['Configured', state.sabnzbdCategory].filter(Boolean).join(' · ')
        : state.sabnzbdSkipped ? 'Skipped during setup' : 'Not configured'),
    '/settings/connections/indexers': describe(connections, (state) => `${state.indexerCount} configured`),
    '/settings/automation': describe(autopilot, (state) =>
      `Recent Wanted autopilot · ${autopilotPhase(state.phase)} · ${customRules(state.enabledCustomRules)}`),
    '/settings/downloads': describe(downloads, (state) => `Preferred Quality up to ${state.preferredQuality.slice(1)}p`),
    '/settings/identification': describe(identification, (state) =>
      `${gateLabel(state.beforeDownload)} before download · ${gateLabel(state.afterDownload)} after`),
    '/settings/library': describe(library, (state) =>
      [state.libraryRoot ?? 'Not configured', state.deleteLeftovers ? 'Remove leftovers' : 'Keep leftovers'].join(' · ')),
    '/settings/library/collection': describe(autopilot, (state) =>
      Number(state.collectionTotal) ? `${state.collectionFiled} of ${state.collectionTotal} filed · ${state.collectionLeft} left in place`
        : 'Scan and review existing files'),
    '/settings/library/collection/undo': 'Preview original paths and return options',
    '/settings/reporting': describe(reporting, channels),
    '/settings/reporting/publications': describe(publications, publishing),
    '/settings/notifications': describe(notifications, (state) => state.error
      ? 'Delivery problem · Check webhook' : state.enabled ? 'Webhook enabled' : state.configured ? 'Webhook off' : 'Not configured'),
    '/settings/backup': exportSummary(),
    '/settings/account': 'Signed in · Change password',
  }
  const pointing = (status.data?.stages ?? [])
    .flatMap((stage) => [...stage.gaps, ...stage.brakes])
    .filter((condition) => !condition.cleared && condition.route?.startsWith('/settings'))
  const routes = [...new Set(pointing.map((condition) => condition.route!.split('?')[0]))]

  return <main className={styles.overview}>
    <header className={styles.maskHeader}>
      <h1>Settings</h1>
      <p className={styles.lede}>Changes take effect without a restart.</p>
    </header>
    {sections.map((section) => (
      <section key={section.title} className={styles.setupSection}>
        <h2>{section.title}</h2>
        <div className={styles.setupCards}>
          {section.items.map(({ to, label, icon }) => (
            <Link key={to} to={{ pathname: to, search }}>
              <span className={styles.cardIcon}><SettingsIcon name={icon} /></span>
              <span><strong>{label}</strong><span>{summaries[to]}</span></span>
              <span aria-hidden="true">›</span>
            </Link>
          ))}
        </div>
      </section>
    ))}
    {routes.length > 0 && <section className={styles.settingConditions}>
      <h2 className={styles.heading}>Limits and attention</h2>
      <p className={styles.detail}>Gaps need a repair. Brakes reflect your choices or scheduled waits.</p>
      {routes.map((route) => {
        const conditions = pointing.filter((condition) => condition.route!.split('?')[0] === route)
        const gaps = conditions.filter((condition) => condition.kind === 'Gap').length
        return <details key={route}>
          <summary>{conditions[0].title} <span>{gaps > 0 ? `${gaps} ${gaps === 1 ? 'Gap' : 'Gaps'}` : `${conditions.length} ${conditions.length === 1 ? 'Brake' : 'Brakes'}`}</span></summary>
          <ul className={styles.pointing}>{conditions.map((condition, index) => <li key={index}>
            <strong>{condition.kind}: {condition.title}</strong>
            <p className={styles.detail}>{condition.detail}</p>
          </li>)}</ul>
          <Link to={conditions[0].route! + (conditions[0].route!.includes('?') ? '' : search)}>Review settings →</Link>
        </details>
      })}
    </section>}
    {status.isError && <p className={styles.detail}>Current Status could not be read. <Link to="/status">Open Status</Link></p>}
  </main>
}

function publishing(state: PublicationProgressState): string {
  if (Number(state.tally.uncertain) > 0) {
    return `${state.tally.uncertain} awaiting a decision`
  }

  if (state.request?.state === 'Running') {
    return `Library request · ${state.request.takenUp} of about ${state.request.selected}`
  }

  if (state.request?.state === 'Paused') return 'Library request paused'

  const owed = Number(state.tally.waiting) + Number(state.tally.ready)

  if (owed > 0) return `${owed} waiting, ${state.tally.submitted} submitted`

  return Number(state.tally.submitted) === 0
    ? 'Nothing submitted'
    : `${state.tally.submitted} submitted, ${state.tally.shown} shown`
}

function gateLabel(gate: string): string {
  return gate === 'ThroughProbable'
    ? 'Probable or better'
    : gate === 'ExactAndStrong'
      ? 'Strong or better'
      : 'Exact only'
}

/**
 * Three switches in a line under a heading, which is one more than a sentence
 * naming each of them can carry. So it counts — except for the one state worth
 * a word of its own, which is ADR 0064's gate: publishing is on and has never
 * been answered, so it is not publishing.
 */
function channels(state: ReportingSettingsState): string {
  if (state.publishGeneratedPreviews && !state.previewPublicationExplained) {
    return 'Confirm publishing settings'
  }

  const on = [
    state.reportFulfilments,
    state.reportConfirmedAssignments,
    state.publishGeneratedPreviews,
  ].filter(Boolean).length

  if (on === 3) return 'All three channels on'
  if (on === 0) return 'All three channels off'

  return `${on} of three channels on`
}
