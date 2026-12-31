import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'

import { readDashboard, type DashboardState } from '../api/client.ts'
import { Artwork } from '../catalogue/Grid.tsx'
import { submissionLabel } from '../download/submission.ts'
import { PageLoading } from '../shell/LoadingScreen.tsx'
import { withReturn } from '../ui/navigation.tsx'
import { relativeDate } from '../ui/relativeDate.ts'
import styles from './DashboardScreen.module.css'

const format = (count: number | string) => Number(count).toLocaleString('en')
const weekday = new Intl.DateTimeFormat('en', { weekday: 'short', timeZone: 'UTC' })
const fullDate = new Intl.DateTimeFormat('en', { dateStyle: 'full', timeZone: 'UTC' })

export function DashboardScreen() {
  const overview = useQuery({
    queryKey: ['dashboard'],
    queryFn: readDashboard,
    refetchOnWindowFocus: true,
    refetchInterval: 15000,
  })
  if (overview.isPending) return <PageLoading label="Loading Dashboard" />

  const data = overview.data
  return (
    <main className={styles.screen}>
      <header className={styles.header}>
        <h1>Dashboard</h1>
        {data && <span>Updated {new Date(overview.dataUpdatedAt).toLocaleTimeString()}</span>}
      </header>
      {overview.isError && <p className={styles.problem} role="alert">
        {data ? 'Refresh failed. Showing the last reading.' : 'The Dashboard could not be read.'}{' '}
        <button type="button" disabled={overview.isFetching} onClick={() => void overview.refetch()}>Try again</button>
      </p>}
      {data && <>
        <Totals data={data} />
        <div className={styles.panels}>
          <Activity days={data.downloadsByDay} />
          <Outstanding data={data} />
        </div>
        <Arrivals entries={data.recent} />
      </>}
    </main>
  )
}

function Totals({ data }: { data: DashboardState }) {
  const total = Number(data.wanted)
  const held = Number(data.heldWanted)
  return (
    <nav className={styles.totals} aria-label="Work overview">
      <Link to="/downloads?state=Outstanding">
        <span>Outstanding Downloads</span>
        <strong>{format(data.outstanding)}</strong>
        <small>View Downloads →</small>
      </Link>
      <Link to="/review-queue">
        <span>Review queue</span>
        <strong className={Number(data.waitingForReview) ? styles.waiting : undefined}>{format(data.waitingForReview)}</strong>
        <small>Awaiting a decision →</small>
      </Link>
      <Link to="/wanted">
        <span>Wanted in Library</span>
        <strong>{format(held)} <span>of {format(total)}</span></strong>
        {total > 0 && <progress aria-label="Wanted Videos held in Library" value={held} max={total} />}
        <small>{total ? `${format(total - held)} missing` : 'View Wanted'} →</small>
      </Link>
    </nav>
  )
}

function Activity({ days }: { days: DashboardState['downloadsByDay'] }) {
  const total = days.reduce((sum, day) => sum + Number(day.count), 0)
  const peak = Math.max(1, ...days.map((day) => Number(day.count)))
  return (
    <section className={styles.panel} aria-labelledby="activity-title">
      <header className={styles.header}>
        <h2 id="activity-title">Download attempts</h2>
        <strong>{format(total)} in 7 days</strong>
      </header>
      <ol className={styles.chart} aria-label="Daily Download attempts, UTC">
        {days.map(({ date, count }) => {
          const day = new Date(`${date}T00:00:00Z`)
          const label = `${fullDate.format(day)} · ${format(count)} ${Number(count) === 1 ? 'attempt' : 'attempts'}`
          return (
            <li key={date} title={label}>
              <span className={styles.column}>
                <strong>{format(count)}</strong>
                <span aria-hidden="true" className={styles.bar} data-empty={!Number(count)} style={{ height: `${Number(count) / peak * 80}%` }} />
              </span>
              <time dateTime={date} aria-label={fullDate.format(day)}>{weekday.format(day)}</time>
            </li>
          )
        })}
      </ol>
      <p className={styles.note}>Local history by creation date · UTC, including today</p>
    </section>
  )
}

function Outstanding({ data }: { data: DashboardState }) {
  return (
    <section className={styles.panel} aria-labelledby="outstanding-title">
      <header className={styles.header}>
        <h2 id="outstanding-title">In progress</h2>
        <Link to="/downloads">All Downloads →</Link>
      </header>
      {data.activeDownloads.length === 0
        ? <p className={styles.empty}>No outstanding Downloads.</p>
        : <ul className={styles.jobs}>
            {data.activeDownloads.map((download) => (
              <li key={download.id}>
                <Link to={withReturn(`/downloads/${download.id}`, '/dashboard')}>
                  <strong title={download.title}>{download.title}</strong>
                  {download.downloadPercent != null && (
                    <progress aria-label={`Download progress for ${download.title}`} value={Number(download.downloadPercent)} max={100} />
                  )}
                  <span title={`${submissionLabel(download)} · Started ${new Date(download.createdAt).toLocaleString()}`}>
                    {download.downloadPercent != null ? `${download.downloadPercent}%` : submissionLabel(download)}
                  </span>
                </Link>
              </li>
            ))}
          </ul>}
      <Link className={styles.note} to="/downloads?state=Completed">
        {format(data.awaitingCollection)} awaiting collection →
      </Link>
    </section>
  )
}

function Arrivals({ entries }: { entries: DashboardState['recent'] }) {
  return (
    <section className={styles.arrivals} aria-labelledby="arrivals-title">
      <header className={styles.header}>
        <h2 id="arrivals-title">Recently filed</h2>
        <Link to="/library">Library →</Link>
      </header>
      {!entries.length ? <p className={styles.empty}>New Library entries will appear here after filing.</p> : (
        <ul className={styles.recent}>
          {entries.map((entry) => (
            <li key={entry.videoId}>
              <Link to={withReturn(`/library/${entry.videoId}`, '/dashboard')}>
                <Artwork title={entry.title} fallbackLabel={entry.site ?? undefined} videoId={entry.artworkId} />
                <strong title={entry.title}>{entry.title}</strong>
                <span className={styles.facts} title={entry.site ?? undefined}>
                  {entry.site && <span>{entry.site}</span>}
                  {entry.qualities.length > 0 && <span>{entry.qualities.join(', ')}</span>}
                </span>
                <time dateTime={entry.filedAt} title={new Date(entry.filedAt).toLocaleString()}>{relativeDate(new Date(entry.filedAt).toISOString().slice(0, 10))}</time>
                {entry.catalogueNotice && <span className={styles.waiting}>{entry.catalogueNotice}</span>}
              </Link>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
