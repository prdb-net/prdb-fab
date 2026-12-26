import { useQuery } from '@tanstack/react-query'
import { NavLink, useLocation } from 'react-router'

import { readAutomationSettings, readStatus, type StatusState } from '../api/client.ts'
import { SettingsIcon, type SettingsIconName } from './SettingsIcon.tsx'
import { sections, settingsSearch } from './sections.ts'
import styles from './Settings.module.css'

export function SettingsRail() {
  const automation = useQuery({ queryKey: ['automation-settings'], queryFn: readAutomationSettings })
  const status = useQuery({ queryKey: ['status'], queryFn: readStatus })
  const marks = conditionRoutes(status.data)

  return (
    <nav className={styles.rail} aria-label="Settings">
      <Group to="/settings" icon="overview" label="Overview" marks={marks} />
      {sections.map((section) => (
        <div key={section.title}>
          <div className={styles.railSection}>{section.title}</div>
          {section.items.map((item) => (
            <div key={item.to}>
              <Group {...item} marks={marks} />
              {item.to === '/settings/automation' && automation.data?.rules.map((rule) => (
                <Group key={rule.id} to={`/settings/automation/rules/${rule.id}`} label={rule.name} marks={marks} nested />
              ))}
            </div>
          ))}
        </div>
      ))}
    </nav>
  )
}

function Group({
  to,
  icon,
  label,
  marks,
  nested = false,
}: {
  to: string
  icon?: SettingsIconName
  label: string
  /** The settings routes Status is currently pointing a Gap or a Brake at. */
  marks: ReadonlyMap<string, 'Gap' | 'Brake'>
  nested?: boolean
}) {
  const location = useLocation()
  const childMarks = to === '/settings/connections/indexers'
    ? [...marks].filter(([path]) => path.startsWith(`${to}/`)).map(([, kind]) => kind)
    : []
  const directMark = marks.get(to)
  const marked = directMark === 'Gap' || childMarks.includes('Gap')
    ? 'Gap'
    : directMark ?? childMarks[0]

  return (
    <NavLink
      to={{ pathname: to, search: settingsSearch(location.search) }}
      className={({ isActive }) =>
        [styles.railRow, nested ? styles.railNested : '', isActive ? styles.railHere : '']
          .filter(Boolean)
          .join(' ')
      }
      end={to !== '/settings/connections/indexers'}
    >
      <span className={styles.railIcon}>{icon ? <SettingsIcon name={icon} /> : null}</span>
      <span className={styles.railLabel}>
        {label}
        {marked && (
          <span className={`${styles.railMark} ${marked === 'Brake' ? styles.railBrake : ''}`} title={marked === 'Gap' ? 'Gap: needs a repair' : 'Brake: deliberate limit or wait'}>
            {marked === 'Gap' ? '!' : 'Ⅱ'}
          </span>
        )}
      </span>
    </NavLink>
  )
}

/**
 * The settings routes Status has a condition on, without their own query — the
 * rail matches the path, and the `from` the route carries is not part of what
 * it identifies.
 */
function conditionRoutes(status: StatusState | undefined): ReadonlyMap<string, 'Gap' | 'Brake'> {
  const routes = new Map<string, 'Gap' | 'Brake'>()

  for (const stage of status?.stages ?? []) {
    for (const condition of [...stage.gaps, ...stage.brakes]) {
      if (condition.cleared || !condition.route) continue

      const target = condition.route.split('?')[0]
      const path = target === '/settings/connections' ? '/settings/connections/indexers' : target

      if (path.startsWith('/settings') && routes.get(path) !== 'Gap') routes.set(path, condition.kind)
    }
  }

  return routes
}
