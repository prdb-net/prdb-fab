import { returnPage, withReturn } from '../ui/navigation.tsx'
import type { SettingsIconName } from './SettingsIcon.tsx'

/** One order and set of destinations for the overview, sidebar and phone menu. */
export const sections = [
  { title: 'Connections', items: [
    { label: 'prdb', icon: 'connections', to: '/settings/connections/prdb' },
    { label: 'SABnzbd', icon: 'download', to: '/settings/connections/sabnzbd' },
    { label: 'Indexers', icon: 'connections', to: '/settings/connections/indexers' },
  ] },
  { title: 'Acquisition', items: [
    { label: 'Automation', icon: 'automation', to: '/settings/automation' },
    { label: 'Downloads', icon: 'download', to: '/settings/downloads' },
    { label: 'Identification', icon: 'identification', to: '/settings/identification' },
  ] },
  { title: 'Library & maintenance', items: [
    { label: 'Library', icon: 'library', to: '/settings/library' },
    { label: 'Collection preparation', icon: 'collection', to: '/settings/library/collection' },
    { label: 'Return imported files', icon: 'return', to: '/settings/library/collection/undo' },
  ] },
  { title: 'Reporting & notifications', items: [
    { label: 'Reporting', icon: 'reporting', to: '/settings/reporting' },
    { label: 'Published previews', icon: 'pictures', to: '/settings/reporting/publications' },
    { label: 'Notifications', icon: 'notifications', to: '/settings/notifications' },
  ] },
  { title: 'Installation', items: [
    { label: 'Backup', icon: 'backup', to: '/settings/backup' },
    { label: 'Account', icon: 'account', to: '/settings/account' },
  ] },
] as const satisfies readonly { title: string; items: readonly { label: string; icon: SettingsIconName; to: string }[] }[]

export type SettingsRoute = typeof sections[number]['items'][number]['to']

export function settingsSearch(search: string) {
  const carried = returnPage(new URLSearchParams(search).get('from'))?.to
  return carried ? `?from=${encodeURIComponent(carried)}` : ''
}

/** Nested forms keep one application address even after a reload. */
export function settingsDestination(to: string, location: { pathname: string; search: string }) {
  if (!to.startsWith('/settings')) return to
  const from = location.pathname.startsWith('/settings')
    ? returnPage(new URLSearchParams(location.search).get('from'))?.to
    : location.pathname + location.search
  return from ? withReturn(to, from) : to
}
