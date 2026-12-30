import { returnPage, ReturnLink, withReturn } from '../ui/navigation.tsx'
import { InfoHelp } from '../ui/InfoHelp.tsx'
import { PageNotice } from '../ui/PageNotice.tsx'
import { Pager } from '../ui/Pager.tsx'
import { readPage } from '../ui/paging.ts'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useLocation, useSearchParams } from 'react-router'

import {
  listReleases,
  listIndexers,
  downloadRelease,
  previewResetDownloads,
  previewReleaseDownload,
  readLatestManualSearch,
  resetDownloads,
  retryManualSearchIndexer,
  startManualSearch,
  type DownloadResetPreview,
  type IdentificationState,
  type ManualSearchView,
  type ReleasePage,
} from '../api/client.ts'
import { cacheDownload } from '../catalogue/activity.ts'
import { ConfirmationDialog } from '../ui/ConfirmationDialog.tsx'
import styles from './ReleaseScreen.module.css'
import { recorded, useDownloadFeedback } from '../download/DownloadFeedback.tsx'
import { videoReleasePath, type ReleaseAddress } from './routes.ts'
import { PageLoading } from '../shell/LoadingScreen.tsx'
import { DownloadOrigin } from '../download/DownloadsScreen.tsx'

const states: readonly IdentificationState[] = [
  'Matched',
  'Ambiguous',
  'SiteOnly',
  'Unknown',
]

export function ReleaseScreen() {
  const [parameters, setParameters] = useSearchParams()
  const context = releaseContext(parameters)
  const stateValue = parameters.get('state')
  const state = states.find((value) => value === stateValue)
  const indexer = parameters.get('indexer') ?? undefined
  const page = readPage(parameters)
  const releases = useQuery({
    queryKey: ['releases', parameters.toString()],
    queryFn: () => {
      if (!context) throw new Error('A Release context is required.')
      return listReleases({ ...context, state, indexer, page })
    },
    enabled: context !== null,
    refetchInterval: context && 'video' in context ? 3000 : false,
  })

  if (!context) {
    return (
      <main className={styles.screen}>
        <InfoHelp label="Releases" heading={<h1>Releases</h1>}>Releases come from your local Indexer Cache. Background sync expands coverage as query budgets allow. <Link to="/status">View sync status</Link>.</InfoHelp>
        <p>Open this table from a Video, Site, or Actor.</p>
      </main>
    )
  }

  if (releases.isPending) return <PageLoading label="Loading Releases" />
  if (!releases.data) {
    const back = returnPage(parameters.get('from')) ?? { to: '/', label: 'What’s new' }
    return (
      <main className={styles.screen}>
        <ReturnLink className={styles.back} to={back.to}>← {back.label}</ReturnLink>
        <h1>Releases</h1>
        <p role="alert">That Release context could not be read.</p>
        <button type="button" onClick={() => void releases.refetch()}>Try again</button>
      </main>
    )
  }

  return (
    <ReleaseTable
      key={releases.data.context.prdbId}
      page={releases.data}
      refreshFailed={releases.isError}
      returnTo={releaseReturn(parameters, releases.data.context)}
      state={state}
      indexer={indexer}
      clearFilters={() => {
        const next = new URLSearchParams(parameters)
        next.delete('state')
        next.delete('indexer')
        next.delete('page')
        setParameters(next)
      }}
      setFilter={(name, value) => {
        const next = new URLSearchParams(parameters)
        if (value) next.set(name, value)
        else next.delete(name)
        next.delete('page')
        setParameters(next)
      }}
      goTo={(wanted) => {
        const next = new URLSearchParams(parameters)
        if (wanted === 1) next.delete('page')
        else next.set('page', String(wanted))
        setParameters(next)
        window.scrollTo({ top: 0 })
      }}
    />
  )
}

function ReleaseTable({
  page,
  refreshFailed,
  returnTo,
  state,
  indexer,
  clearFilters,
  setFilter,
  goTo,
}: {
  page: ReleasePage
  refreshFailed: boolean
  returnTo: { to: string; label: string }
  state: IdentificationState | undefined
  indexer: string | undefined
  clearFilters: () => void
  setFilter: (name: 'state' | 'indexer', value: string) => void
  goTo: (page: number) => void
}) {
  const total = Number(page.total)
  const current = Number(page.page)
  const pages = Math.max(1, Math.ceil(total / Number(page.pageSize)))
  const heldQualities = page.acquisition?.heldQualities ?? []
  const held = heldQualities.length > 0

  const location = useLocation()
  return (
    <main className={styles.screen}>
      <ReturnLink className={styles.back} to={returnTo.to}>
        &larr; {returnTo.label}
      </ReturnLink>
      {refreshFailed && <p role="alert">Refresh failed. Showing the last known Releases.</p>}
      <div className={styles.heading}>
        <div>
          <InfoHelp label="Releases" heading={<h1>Releases</h1>}>Releases come from your local Indexer Cache. Background sync expands coverage as query budgets allow. <Link to="/status">View sync status</Link>.</InfoHelp>
          <p className={styles.context}>
            For {page.context.kind.toLowerCase()} <strong>{page.context.title}</strong>
          </p>
        </div>
        <span className={styles.count}>{total.toLocaleString('en')} {total === 1 ? 'release' : 'releases'}</span>
      </div>

      {held && (
        <section className={styles.libraryNotice}>
          <div>
            <h2>Already in your Library</h2>
            <p>
              Stored in {heldQualities.join(', ')}. Download only if you want another version.
            </p>
          </div>
          <Link to={withReturn(`/library/${page.context.prdbId}`, location.pathname + location.search)}>View in Library</Link>
        </section>
      )}

      {!page.recentWindow.complete && <p className={styles.boundary}>
        Initial sync is still filling. More Releases may appear. <Link to="/status">View Status</Link>
      </p>}

      {page.acquisition && (
        <AcquisitionSummary title={page.context.title} videoId={page.context.prdbId} acquisition={page.acquisition} />
      )}

      {page.context.kind === 'Video' && (
        <ManualSearchPanel videoId={page.context.prdbId} held={held} />
      )}

      <div className={styles.filters}>
        <label>
          Identification State
          <select
            id="releases-state"
            name="state"
            value={state ?? ''}
            onChange={(event) => setFilter('state', event.target.value)}
          >
            <option value="">All visible states</option>
            {states.map((value) => (
              <option value={value} key={value}>
                {stateLabel(value)}
              </option>
            ))}
          </select>
        </label>
        <label>
          Indexer
          <select
            id="releases-indexer"
            name="indexer"
            value={indexer ?? ''}
            onChange={(event) => setFilter('indexer', event.target.value)}
          >
            <option value="">All Indexers</option>
            {page.indexers.map((entry) => (
              <option value={entry.id} key={entry.id}>
                {entry.name}
              </option>
            ))}
          </select>
        </label>
      </div>

      {current > pages ? null : page.releases.length === 0 ? (
        <ReleaseEmpty
          filtered={Boolean(state || indexer)}
          returnTo={returnTo}
          clearFilters={clearFilters}
        />
      ) : (
        <div className={styles.tableFrame}>
          <table>
            <thead>
              <tr>
                <th scope="col">Release</th>
                <th scope="col">Size</th>
                <th scope="col">Identification</th>
                <th scope="col" className={styles.actionColumn}>Action</th>
              </tr>
            </thead>
            <tbody>
              {page.releases.map((release) => (
                <tr key={String(release.id)}>
                  <td data-label="Release">
                    <div className={styles.releaseFacts}>
                      <strong>{release.indexer.name}</strong>
                      {release.qualityHint && (
                        <span className={styles.quality} title="From the Release name. Quality is measured after download.">
                          {release.qualityHint} hint
                        </span>
                      )}
                      <span>{release.rankingPosition ? `Rank ${release.rankingPosition}` : rankingLabel(release)}</span>
                    </div>
                    <span className={styles.release} title={release.title}>{release.title}</span>
                    <details className={styles.releaseDetails}>
                      <summary>Release details</summary>
                      <dl>
                        <div><dt>First seen</dt><dd>{firstSeen(release.firstSeenAt)}</dd></div>
                        <div><dt>Indexer rank</dt><dd>{release.indexer.rank}</dd></div>
                        <div><dt>Matched by</dt><dd>{release.matchedBy ? words(release.matchedBy) : 'Not identified'}</dd></div>
                        <div><dt>Automation</dt><dd>{automationExplanation(release)}</dd></div>
                      </dl>
                    </details>
                  </td>
                  <td data-label="Size" className={styles.size}>{size(release.size)}</td>
                  <td data-label="Identification">
                    <span className={styles.state}>{stateLabel(release.identificationState)}</span>
                    {release.confidence && release.confidence !== 'None' && (
                      <strong className={styles.confidence} data-confidence={release.confidence}>{release.confidence} confidence</strong>
                    )}
                    {page.context.kind !== 'Video' && identification(release)}
                  </td>
                  <td data-label="Action" className={styles.actionColumn}>
                    <ReleaseActionCell page={page} release={release} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <PageNotice page={current} pages={pages} />
      <Pager goTo={goTo} page={current} pages={pages} />

    </main>
  )
}

function ReleaseActionCell({
  page,
  release,
}: {
  page: ReleasePage
  release: ReleasePage['releases'][number]
}) {
  const location = useLocation()
  if (page.context.kind !== 'Video') {
    return release.video ? (
      <Link to={videoReleasePath(release.video.prdbId, location.pathname + location.search)}>Open identified Video</Link>
    ) : actionReason(release)
  }
  if (release.video && release.rankingPosition) {
    return (
      <DownloadAction
        title={page.context.title}
        releaseId={release.id}
        videoId={page.context.prdbId}
      />
    )
  }
  if (release.rankingExclusion === 'Consumed') {
    return 'Already used for this Video'
  }
  return release.rankingExclusion
    ? `Cannot download — ${words(release.rankingExclusion)}`
    : actionReason(release)
}

function words(value: string) {
  return value.replace(/([a-z])([A-Z])/g, '$1 $2').toLowerCase()
}

function actionReason(release: ReleasePage['releases'][number]): string {
  const reasons: Record<IdentificationState, string> = {
    Unexamined: 'Cannot download — not screened yet',
    Unremarkable: 'Cannot download — not a relevant Release',
    Awaiting: 'Cannot download — awaiting Identification',
    Matched: 'Not eligible for this Video',
    Ambiguous: 'Cannot download — ambiguous Video',
    SiteOnly: 'Cannot download — Site-Only Match',
    Unknown: 'Cannot download — no Video identified',
  }
  return reasons[release.identificationState]
}

function releaseReturn(
  parameters: URLSearchParams,
  context: ReleasePage['context'],
): { to: string; label: string } {
  const supplied = returnPage(parameters.get('from'))
  if (supplied) return supplied

  if (context.kind === 'Site') {
    return { to: `/sites/${context.prdbId}`, label: context.title }
  }
  if (context.kind === 'Actor') {
    return { to: `/actors/${context.prdbId}`, label: context.title }
  }
  return { to: '/', label: 'What’s new' }
}

function ManualSearchPanel({ videoId, held }: { videoId: string; held: boolean }) {
  const queryClient = useQueryClient()
  const latest = useQuery({
    queryKey: ['manual-search', videoId],
    queryFn: () => readLatestManualSearch(videoId),
    refetchInterval: (query) => query.state.data?.active ? 1500 : false,
  })
  const indexers = useQuery({ queryKey: ['indexers'], queryFn: listIndexers })
  const start = useMutation({
    mutationFn: (indexerId: string | null) => startManualSearch(videoId, indexerId),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['manual-search', videoId] })
      await queryClient.invalidateQueries({ queryKey: ['releases'] })
    },
  })
  const retry = useMutation({
    mutationFn: ({ searchId, indexerId }: { searchId: string; indexerId: string }) =>
      retryManualSearchIndexer(searchId, indexerId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['manual-search', videoId] }),
  })

  return (
    <section className={styles.manualSearch}>
      <div className={styles.manualSearchHeading}>
        <div>
          <InfoHelp label="Search Indexers" heading={<h2>{held ? 'Find another Release' : 'Search Indexers'}</h2>}>
            Search your enabled Indexers for this Video. Results appear here as they are identified. Daily query budgets still apply.
          </InfoHelp>
        </div>
        <form onSubmit={(event) => {
          event.preventDefault()
          const selected = String(new FormData(event.currentTarget).get('indexer') ?? '')
          start.mutate(selected || null)
        }}>
          <select name="indexer" aria-label="Indexer for manual search">
            <option value="">All enabled Indexers</option>
            {indexers.data?.filter((indexer) => indexer.enabled).map((indexer) => (
              <option key={indexer.id} value={indexer.id}>{indexer.name}</option>
            ))}
          </select>
          <button type="submit" disabled={start.isPending || latest.data?.active === true}>
            {start.isPending ? 'Queueing…' : latest.data?.active ? 'Search in progress' : 'Search now'}
          </button>
        </form>
      </div>
      {start.data && <p className={styles.searchVerdict}>{start.data.detail}</p>}
      {start.isError && <p className={styles.searchVerdict}>The Manual Search could not be queued.</p>}
      {latest.isError && <p role="alert">Could not read the latest Indexer search.</p>}
      {retry.isError && <p role="alert">The retry could not be queued.</p>}
      {latest.data && <ManualSearchProgress search={latest.data} retry={(indexerId) => retry.mutate({ searchId: latest.data!.id, indexerId })} />}
    </section>
  )
}

function ManualSearchProgress({ search, retry }: { search: ManualSearchView; retry: (indexerId: string) => void }) {
  const results = search.results
  const summary = <><strong>{phaseLabel(search.phase)}</strong> · {Number(results.seen)} results seen, {Number(results.added)} new</>
  const detail = (
    <>
      <p>Query “{search.query}”</p>
      <p className={styles.secondary}>
        {Number(results.pending)} awaiting screening or Identification · {Number(results.matchedVideo)} matched this Video · {Number(results.ambiguous)} ambiguous · {Number(results.siteOnly)} Site-Only Match · {Number(results.unknown)} unknown
      </p>
      <ul>
        {search.indexers.map((part) => (
          <li key={part.indexerId}>
            <strong>{part.indexer}</strong> — {part.state}
            {part.detail && `: ${part.detail}`}
            {part.deferredUntil && ` until ${new Date(part.deferredUntil).toLocaleString()}`}
            {part.canRetry && <button type="button" onClick={() => retry(part.indexerId)}>Retry</button>}
          </li>
        ))}
      </ul>
    </>
  )
  const done = !search.active && search.phase === 'Complete'
    && !search.indexers.some((part) => part.state === 'Failed' || part.canRetry)
  return done
    ? <details className={styles.searchProgress}><summary>{summary}</summary>{detail}</details>
    : <div className={styles.searchProgress}><p role="status">{summary}</p>{detail}</div>
}

function phaseLabel(phase: ManualSearchView['phase']): string {
  const labels: Record<ManualSearchView['phase'], string> = {
    Queued: 'Queued',
    Searching: 'Searching Indexers',
    Deferred: 'Waiting for query budget',
    Identifying: 'Identifying Releases',
    Complete: 'Search complete',
    Failed: 'Search failed',
  }
  return labels[phase]
}

function AcquisitionSummary({
  videoId,
  title,
  acquisition,
}: {
  title: string
  videoId: string
  acquisition: NonNullable<ReleasePage['acquisition']>
}) {
  const queryClient = useQueryClient()
  const [confirming, setConfirming] = useState<DownloadResetPreview | null>(null)

  // ADR 0058: confirmed in the application. ADR 0040 has the backend compute
  // what the act covers, so the preview's own list is what the dialog names and
  // what the act is then given.
  const ask = useMutation({
    mutationFn: () => previewResetDownloads(videoId),
    onSuccess: (preview) => setConfirming(preview),
  })
  const reset = useMutation({
    mutationFn: (preview: DownloadResetPreview) =>
      resetDownloads(videoId, preview.downloads.map((download) => download.id)),
    onSuccess: () => {
      setConfirming(null)
      void queryClient.invalidateQueries({ queryKey: ['dashboard'] })
      void queryClient.invalidateQueries({ queryKey: ['catalogue'] })
      void queryClient.invalidateQueries({ queryKey: ['releases'] })
      void queryClient.invalidateQueries({ queryKey: ['downloads'] })
    },
  })

  const spent = Number(acquisition.downloadsSpent)
  const budget = Number(acquisition.retryBudget)
  const ready = spent < budget ? acquisition.nextRelease : null
  const held = acquisition.heldQualities.length > 0
  const heading = held
    ? ready ? 'Another Release is available' : 'No alternative Release ready'
    : ready ? 'Ready to download' : 'No download-ready Release'
  return (
    <section className={`${styles.acquisition} ${ready ? styles.ready : ''}`}>
      <div className={styles.acquisitionHeading}>
        <div>
          <h2>{heading}</h2>
          {held && !ready ? (
            <p>
              {spent === 0
                ? 'No Download was needed for the copy in your Library.'
                : `${spent === 1 ? 'One Release has' : `${spent} Releases have`} already been used. Your Library copy does not need another Download.`}
            </p>
          ) : spent >= budget ? (
            <p>The retry budget is spent ({spent} of {budget} attempts).</p>
          ) : ready ? (
            <p>
              {held ? 'Best available alternative' : 'Best available Release'}:{' '}
              <strong>{ready.title}</strong>
              <span className={styles.secondary}>Attempt {spent + 1} of {budget}</span>
            </p>
          ) : (
            <p>
              No unused Release is ready to download.
              {acquisition.siteIgnored && ' You ignore this Site, so its Releases are not kept up to date. Search the Indexers to check them again.'}
            </p>
          )}
        </div>
        <div className={styles.acquisitionActions}>
          {ready && (
            <DownloadAction
              title={title}
              releaseId={ready.id}
              videoId={videoId}
              label={held ? 'Download another Release' : 'Download best Release'}
            />
          )}
        </div>
      </div>
      {ask.data && ask.data.outcome !== 'Ready' && (
        <p className={styles.secondary}>{ask.data.detail}</p>
      )}
      {/* The history can change while the dialog is open. */}
      {reset.data && reset.data.outcome !== 'Reset' && (
        <p className={styles.secondary} role="alert">{reset.data.detail}</p>
      )}
      {(ask.isError || reset.isError) && (
        <p className={styles.secondary}>The Download history could not be checked.</p>
      )}

      {confirming && confirming.outcome === 'Ready' && (
        <ConfirmationDialog
          title={`Reset this Video's ${confirming.downloads.length} Download attempt(s)?`}
          confirmLabel="Reset the history"
          danger
          busy={reset.isPending}
          onCancel={() => setConfirming(null)}
          onConfirm={() => reset.mutate(confirming)}
        >
          <p>
            This deletes only the local Download history, restores the full retry
            budget, and allows these Releases to be chosen again. Any SABnzbd jobs
            are left untouched and will no longer be followed.
          </p>
          <ul className={styles.attempts}>
            {confirming.downloads.map((download) => (
              <li key={download.id}>
                <strong>{downloadStateLabel(download.state)}</strong>
                {download.cause && ` / ${download.cause}`} — {download.submittedName}
              </li>
            ))}
          </ul>
        </ConfirmationDialog>
      )}
      {(acquisition.downloads.length > 0 || spent > 0) && (
        <details className={styles.history}>
          <summary>Download history · {spent} of {budget} attempts used</summary>
          <ul className={styles.attempts}>
            {acquisition.downloads.map((download) => (
              <li key={download.id}>
                <strong>{downloadStateLabel(download.state)}</strong>
                {download.cause && ` / ${words(download.cause)}`} — {download.submittedName}
                {' · '}<DownloadOrigin origin={download.origin} />
              </li>
            ))}
          </ul>
          {spent > 0 && <button
            type="button"
            disabled={ask.isPending || reset.isPending}
            onClick={() => {
              reset.reset()
              ask.mutate()
            }}
          >
            {ask.isPending ? 'Checking…' : 'Reset Download history'}
          </button>}
        </details>
      )}
    </section>
  )
}

function DownloadAction({
  title,
  releaseId,
  videoId,
  label = 'Download',
}: {
  releaseId: number | string
  videoId: string
  label?: string
  title: string
}) {
  const location = useLocation()
  const { notify } = useDownloadFeedback()
  const queryClient = useQueryClient()
  const action = useMutation({
    mutationFn: async () => {
      const preview = await previewReleaseDownload(releaseId, videoId)
      if (preview.outcome !== 'Ready' || !preview.downloadId) return preview
      return downloadRelease(releaseId, videoId, preview.downloadId)
    },
    onSuccess: (answer) => {
      if ('state' in answer && recorded(answer.outcome)) {
        cacheDownload(queryClient, videoId, answer)
        notify({ id: answer.downloadId, title, outcome: answer.outcome, from: location.pathname + location.search })
      }
      void queryClient.invalidateQueries({ queryKey: ['catalogue'] })
      void queryClient.invalidateQueries({ queryKey: ['dashboard'] })
      void queryClient.invalidateQueries({ queryKey: ['releases'] })
      void queryClient.invalidateQueries({ queryKey: ['downloads'] })
    },
  })

  const answer = action.data
  const outcome = answer && 'outcome' in answer ? answer.outcome : null
  const detail = answer && 'detail' in answer ? answer.detail : null

  return (
    <div className={styles.action}>
      <button type="button" onClick={() => action.mutate()} disabled={action.isPending}>
        {action.isPending ? 'Submitting…' : label}
      </button>
      {outcome && <span data-outcome={outcome}>{detail}</span>}
      {action.isError && <span>The Download could not be planned.</span>}
    </div>
  )
}

function ReleaseEmpty({
  filtered,
  returnTo,
  clearFilters,
}: {
  filtered: boolean
  returnTo: { to: string; label: string }
  clearFilters: () => void
}) {
  return (
    <div className={styles.empty}>
      <strong>{filtered ? 'No Releases match these filters.' : 'No cached Releases yet.'}</strong>
      <p>
        {filtered
          ? 'Clear the filters to see every cached result for this context.'
          : 'Discovery runs in the background. You can return later or choose another Video; opening this page does not start an Indexer search.'}
      </p>
      {filtered ? (
        <button type="button" onClick={clearFilters}>Clear filters</button>
      ) : (
        <ReturnLink to={returnTo.to}>Back to {returnTo.label}</ReturnLink>
      )}
    </div>
  )
}

function releaseContext(parameters: URLSearchParams): ReleaseAddress | null {
  const choices = (['video', 'site', 'actor'] as const)
    .map((name) => ({ name, value: parameters.get(name) }))
    .filter((choice): choice is { name: 'video' | 'site' | 'actor'; value: string } =>
      Boolean(choice.value),
    )

  if (choices.length !== 1) return null
  const selected = choices[0]
  if (selected.name === 'video') return { video: selected.value }
  if (selected.name === 'site') return { site: selected.value }
  return { actor: selected.value }
}

function identification(release: ReleasePage['releases'][number]) {
  if (release.video) {
    return (
      <>
        <strong>{release.video.title}</strong>
        {release.video.site && <span className={styles.secondary}>{release.video.site}</span>}
      </>
    )
  }

  if (release.candidates.length > 0) {
    return (
      <>
        <strong>Candidates — no Video selected</strong>
        <span className={styles.secondary}>
          {release.candidates.map((candidate) => candidate.title).join(' · ')}
        </span>
      </>
    )
  }

  if (release.siteOnlyMatch) {
    return (
      <>
        <strong>Site-Only Match — no Video identified</strong>
        <span className={styles.secondary}>{release.siteOnlyMatch.title}</span>
      </>
    )
  }

  return 'No Video identified'
}

function automationExplanation(release: ReleasePage['releases'][number]) {
  if (release.applicableRules.length > 0) {
    return (
      <>
        <strong>Matching rules</strong>
        {release.applicableRules.map((rule) => (
          <Link className={styles.secondary} key={rule.id} to={`/settings/automation/rules/${rule.id}`}>
            {rule.name}
          </Link>
        ))}
      </>
    )
  }
  if (!release.automaticDecisionReason) return 'Not evaluated'
  const reasons: Record<string, string> = {
    NotWanted: 'Video is not Wanted',
    SiteIgnored: 'Site is ignored',
    VideoUnavailable: 'Video is unavailable at prdb',
    ConfidenceGate: 'Identification does not meet automatic Download settings',
    Size: 'No rule permits this Release size',
    CollectionPreparation: 'Waiting for the collection inventory and approved import',
    WantedBaseline: 'Waiting for the complete Wanted baseline and initial selection',
    OutsideRecentWanted: 'Outside the supplied recent Wanted selection; manual Download remains available',
    IndexerNotAllowed: 'No enabled rule allows this Indexer',
    HeldVideo: 'Video is already held in the Library',
    OpenReviewQueue: 'Waiting for this Video’s Review Queue entry',
    AutomaticDownloadCap: 'Waiting for the automatic Download cap',
    RetryBudgetSpent: 'Retry Budget is spent',
    NoReleasesLeft: 'No unconsumed Release remains',
    DownloadInFlight: 'Waiting for this Video’s current Download',
  }
  return reasons[release.automaticDecisionReason] ?? release.automaticDecisionReason
}

function stateLabel(state: IdentificationState): string {
  return state === 'SiteOnly' ? 'Site-Only Match' : state
}

function rankingLabel(release: ReleasePage['releases'][number]): number | string {
  if (release.rankingPosition !== null) return Number(release.rankingPosition)
  if (release.rankingExclusion === 'Consumed') return 'Used'
  return release.rankingExclusion ? `Excluded — ${words(release.rankingExclusion)}` : '—'
}

function downloadStateLabel(state: NonNullable<ReleasePage['acquisition']>['downloads'][number]['state']): string {
  const labels: Record<string, string> = {
    Outstanding: 'Downloading',
    Completed: 'Downloaded — processing files',
    Collected: 'Downloaded',
    Failed: 'Download failed',
    Abandoned: 'No longer followed',
  }
  return labels[state] ?? state
}

function size(bytes: number | string | null): string {
  if (bytes === null) return 'Unknown'
  const value = Number(bytes)
  return `${(value / 1024 / 1024 / 1024).toFixed(value >= 10 * 1024 ** 3 ? 0 : 1)} GiB`
}

function firstSeen(value: string): string {
  return new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' }).format(
    new Date(value),
  )
}
