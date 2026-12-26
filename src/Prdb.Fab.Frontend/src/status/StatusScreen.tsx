import { useEffect, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useSearchParams } from 'react-router'

import { readStatus, runRoutineNow, type StatusState } from '../api/client.ts'
import { withReturn } from '../ui/navigation.tsx'
import { PageLoading } from '../shell/LoadingScreen.tsx'
import styles from './StatusScreen.module.css'

export function StatusScreen() {
  const [parameters, setParameters] = useSearchParams()
  const queryClient = useQueryClient()
  const status = useQuery({
    queryKey: ['status'],
    queryFn: readStatus,
    refetchInterval: 5000,
  })
  const now = useNow()
  const runNow = useMutation({
    mutationFn: ({ name, target }: { name: string; target: string | null }) => runRoutineNow(name, target),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['status'] }),
  })

  if (status.isPending) return <PageLoading label="Reading Status" />
  if (!status.data) return <main className={styles.screen}><h1>Status</h1><p role="alert">Status could not be read.</p>
    <button className={styles.action} onClick={() => void status.refetch()} type="button">Try again</button>
  </main>

  const answer = status.data
  const gaps = answer.stages.flatMap((stage) => stage.gaps.filter((gap) => !gap.cleared).map((gap) => ({ stage, gap })))
  const brakes = answer.stages.reduce((count, stage) => count + stage.brakes.length, 0)
  const selected = answer.stages.find((stage) => stage.id === parameters.get('stage')) ?? gaps[0]?.stage ?? answer.stages[0]
  const select = (id: string, reveal = false) => {
    const next = new URLSearchParams(parameters)
    next.set('stage', id)
    setParameters(next)
    if (reveal) requestAnimationFrame(() => {
      const stage = document.getElementById('stage-details')
      stage?.focus({ preventScroll: true })
      stage?.scrollIntoView({ block: 'start' })
    })
  }
  return (
    <main className={styles.screen}>
      <header className={styles.heading}>
        <h1>Status</h1>
        <span className={`${styles.gapCount} ${!gaps.length ? styles.healthy : ''}`}>
          {gaps.length} {gaps.length === 1 ? 'Gap' : 'Gaps'}
        </span>
      </header>
      {status.isError && <p role="alert">Refresh failed. Showing the last known Status.</p>}
      <p className={styles.useful}>
        {answer.lastUsefulAct?.at
          ? <><span>Last activity</span> {answer.lastUsefulAct.act} <time title={localTime(answer.lastUsefulAct.at)} dateTime={answer.lastUsefulAct.at}>{ago(answer.lastUsefulAct.at, now)}</time></>
          : 'No Releases cached, Downloads started or files filed yet.'}
      </p>

      {gaps.length > 0 && <section className={styles.attention} aria-labelledby="needs-attention">
        <h2 id="needs-attention">Needs attention</h2>
        {gaps.map(({ gap, stage }, index) => (
          <article key={`${stage.id}-${gap.title}-${index}`} className={styles.repair}>
            <div>
              <span>{stage.title}</span>
              <strong>{gap.title}</strong>
              <p>{gap.detail}</p>
            </div>
            {gap.route && gap.route !== '/status'
              ? <Link className={styles.action} to={gap.route.startsWith('/settings')
                ? withReturn(gap.route, parameters.size ? `/status?${parameters}` : '/status') : gap.route}>
                  {repairLabel(gap.route)}
                </Link>
              : <button className={styles.action} onClick={() => select(stage.id, true)} type="button">View stage</button>}
          </article>
        ))}
      </section>}

      <div className={styles.heading}>
        <h2>All stages</h2>
        <span className={styles.quiet}>{brakes} {brakes === 1 ? 'Brake' : 'Brakes'} · deliberate limits or waits</span>
      </div>
      <nav className={styles.stagePicker} aria-label="Loop stages">
        {answer.stages.map((stage, index) => {
          const count = stage.gaps.filter((gap) => !gap.cleared).length
          return <button type="button" key={stage.id}
            aria-pressed={stage.id === selected?.id}
            onClick={() => select(stage.id)}>
            <strong><span className={styles.stageNumber}>{index + 1}</span> {stage.title}</strong>
            <span className={styles.quiet}>
              <span className={count ? styles.gapLabel : undefined}>{count} {count === 1 ? 'Gap' : 'Gaps'}</span>
              {' · '}{stage.brakes.length} {stage.brakes.length === 1 ? 'Brake' : 'Brakes'}
            </span>
          </button>
        })}
      </nav>
      {runNow.isError && <p className={styles.gapLabel} role="alert">The routine could not be requested. Try again.</p>}

      <div className={styles.details} id="stage-details" tabIndex={-1}>
        {selected && (
          <Stage
            key={selected.id}
            stage={selected}
            number={answer.stages.indexOf(selected) + 1}
            now={now}
            running={runNow.isPending ? runNow.variables : null}
            onRun={(name, target) => runNow.mutate({ name, target })}
          />
        )}
      </div>
      <nav className={styles.related} aria-label="Related work surfaces">
        {answer.related.map((link) => <Link key={link.route} to={link.route}>{link.label}</Link>)}
        <span>Updates every 5 seconds</span>
      </nav>
    </main>
  )
}

function repairLabel(route: string): string {
  if (route.startsWith('/library')) return 'View files'
  if (route.startsWith('/settings/connections/indexers/')) return 'Edit Indexer'
  if (route.startsWith('/settings/connections')) return 'Open connection settings'
  if (route.startsWith('/settings/library/collection/undo')) return 'View returns'
  if (route.startsWith('/settings/library/collection')) return 'Review collection'
  if (route.startsWith('/settings')) return 'Open settings'
  if (route.startsWith('/review-queue')) return 'Review files'
  if (route.startsWith('/releases')) return 'View Releases'
  return 'View details'
}

function Stage({
  stage,
  number,
  now,
  running,
  onRun,
}: {
  stage: StatusState['stages'][number]
  number: number
  now: number
  running: { name: string; target: string | null } | null
  onRun: (name: string, target: string | null) => void
}) {
  return (
    <section className={styles.stage}>
      <header className={styles.stageHeading}>
        <span>{number}</span><h2>{stage.title}</h2>
      </header>

      {stage.gaps.filter((gap) => gap.cleared).map((condition, index) => (
        <Condition condition={condition} key={`${condition.title}-${index}`} />
      ))}
      {stage.brakes.filter((condition) => !condition.deferral).map((condition, index) => (
        <Condition condition={condition} key={`${condition.title}-${index}`} />
      ))}
      <DeferredWork stages={[stage]} />

      {stage.facts.length > 0 && <dl className={styles.facts}>
        {stage.facts.map((fact) => <div key={`${fact.label}-${fact.value}`}>
          <dt>{fact.route ? <Link to={fact.route}>{fact.label}</Link> : fact.label}</dt>
          <dd>{fact.value}</dd>
        </div>)}
      </dl>}

      <details className={styles.technical}>
        <summary>Technical details <span>{stage.routines.length} routines</span></summary>
        <div className={styles.routines}>
        {stage.routines.map((routine) => {
          const isRunning = running?.name === routine.name && running.target === routine.target
          return <article className={styles.routine} key={`${routine.name}-${routine.target ?? ''}`}>
            <div className={styles.routineTop}>
              <strong>{routine.label}</strong>
              <button
                type="button"
                disabled={isRunning || routine.runNowPending}
                onClick={() => onRun(routine.name, routine.target)}
              >
                {isRunning ? 'Requesting…' : routine.runNowPending ? 'Scheduled' : 'Run now'}
              </button>
            </div>
            <dl className={styles.routineFacts}>
              {routine.workSetSize !== null && <Fact label="Work set" value={String(routine.workSetSize)} />}
              <Fact label="Last completed item" value={when(routine.lastCompletedAt, now)} />
              <Fact label="Last success" value={when(routine.lastSuccessAt, now)} />
              {routine.resultsSeen !== null && <Fact label="Results seen" value={String(routine.resultsSeen)} />}
              {routine.rowsAdded !== null && <Fact label="Rows added" value={String(routine.rowsAdded)} />}
            </dl>
            {routine.backingOff && <p className={styles.backoff}>Waiting to retry after {routine.consecutiveFailures} consecutive failures. No Gap has been raised yet.</p>}
            {routine.lastRunNowOutcome && <p className={styles.runVerdict}>
              <strong>{routine.lastRunNowOutcome}:</strong> {routine.lastRunNowDetail}
            </p>}
          </article>
        })}
      </div>
      </details>
    </section>
  )
}

function DeferredWork({ stages }: { stages: StatusState['stages'] }) {
  type Condition = StatusState['stages'][number]['brakes'][number]
  const groups = new Map<string, Condition[]>()
  for (const condition of stages.flatMap((stage) => stage.brakes)) {
    if (!condition.deferral) continue
    // Group waits by service; each reason, reserve limit and retry time remains
    // available in the disclosure instead of repeating a card for every target.
    const key = condition.deferral.source
    const group = groups.get(key) ?? []
    group.push(condition)
    groups.set(key, group)
  }
  if (groups.size === 0) return null

  return <section aria-label="Deliberate waits" className={styles.waits}>
    {[...groups].map(([key, conditions]) => {
      const first = conditions[0].deferral!
      const reasons = new Set(conditions.map((condition) => condition.deferral!.reason))
      const earliest = conditions.reduce((at, condition) =>
        new Date(condition.deferral!.retryAt) < new Date(at) ? condition.deferral!.retryAt : at, first.retryAt)
      return <article key={key} className={`${styles.condition} ${styles.brake}`}>
        <span>Brake</span>
        <div>
          <strong>{first.source === 'prdb' ? 'prdb work is waiting' : 'Scheduled work is waiting'}</strong>
          <p>{reasons.size === 1 ? first.reason : `${conditions.length} work items are waiting; expand below for their reasons`}. Next work may be due at <time dateTime={earliest}>{localTime(earliest)}</time>.</p>
          <details>
            <summary>{conditions.length} affected {conditions.length === 1 ? 'work item' : 'work items'}</summary>
            <ul className={styles.waitItems}>
              {conditions.map((condition, index) => {
                const wait = condition.deferral!
                return <li key={`${condition.stage}-${condition.title}-${wait.target}-${index}`}>
                  <strong>{wait.work}</strong>
                  <span>{wait.reason}</span>
                  {wait.target && <span className={styles.waitTarget}>{wait.target}</span>}
                  <span>May be due at <time dateTime={wait.retryAt}>{localTime(wait.retryAt)}</time></span>
                  {condition.route && <Link to={condition.route}>Review this choice</Link>}
                </li>
              })}
            </ul>
          </details>
        </div>
      </article>
    })}
  </section>
}

function localTime(value: string): string {
  return new Intl.DateTimeFormat(undefined, {
    month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit', timeZoneName: 'short',
  }).format(new Date(value))
}

function Condition({ condition }: { condition: StatusState['stages'][number]['gaps'][number] }) {
  return <article className={`${styles.condition} ${condition.kind === 'Gap' ? styles.gap : styles.brake} ${condition.cleared ? styles.cleared : ''}`}>
    <span>{condition.cleared ? 'Cleared Gap' : condition.kind}</span>
    <div>
      <strong>{condition.title}</strong>
      <p>{condition.detail}</p>
      {condition.route && !condition.cleared && <Link to={condition.route}>Review this choice</Link>}
    </div>
  </article>
}

function Fact({ label, value }: { label: string; value: string }) {
  return <div><dt>{label}</dt><dd>{value}</dd></div>
}

function useNow(): number {
  const [now, setNow] = useState(Date.now())
  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 1000)
    return () => window.clearInterval(timer)
  }, [])
  return now
}

function when(value: string | null, now: number): string {
  return value ? ago(value, now) : 'Never'
}

function ago(value: string, now: number): string {
  const seconds = Math.max(0, Math.floor((now - new Date(value).getTime()) / 1000))
  if (seconds < 60) return `${seconds}s ago`
  const minutes = Math.floor(seconds / 60)
  if (minutes < 60) return `${minutes}m ago`
  const hours = Math.floor(minutes / 60)
  if (hours < 48) return `${hours}h ago`
  return `${Math.floor(hours / 24)}d ago`
}
