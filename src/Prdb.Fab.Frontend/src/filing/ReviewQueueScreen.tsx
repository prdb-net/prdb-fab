import { useEffect, useId, useRef, useState } from 'react'
import { keepPreviousData, useInfiniteQuery, useMutation, useQueries, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from 'react-router'

import {
  confirmReviewProposals,
  deleteReviewEntries,
  dismissReviewEntries,
  fileOnlyCopyFromReview,
  fileReviewAs,
  previewReviewDelete,
  readReviewQueue,
  readVideoActivity,
  reviewContactSheetUrl,
  replaceFromReview,
  searchReviewVideos,
  type CatalogueVideoFilter,
  type ReviewConfirmVerdict,
  type ReviewQueueEntry,
  type ReviewQueueGroup,
  type ReviewSelectionPreview,
  type ReviewVideo,
} from '../api/client.ts'
import { activityKey, downloadLabel } from '../catalogue/activity.ts'
import { Artwork } from '../catalogue/Grid.tsx'
import { VideoFilters } from '../catalogue/VideoFilters.tsx'
import { ConfirmationDialog } from '../ui/ConfirmationDialog.tsx'
import { gridData, nextPage } from '../ui/gridQuery.ts'
import { LoadMore } from '../ui/LoadMore.tsx'
import { ReturnLink, returnPage } from '../ui/navigation.tsx'
import { PageNotice } from '../ui/PageNotice.tsx'
import { Pager } from '../ui/Pager.tsx'
import { choice, readPaged, useListAddress } from '../ui/paging.ts'
import styles from './Filing.module.css'

/** Nothing chosen is everything waiting, which leaves out what has no match (ADR 0069). */
type Shown = ReviewQueueGroup | ''

const groups: { value: Shown; label: string; explanation: string }[] = [
  { value: '', label: 'Waiting for you', explanation: 'prdb proposes a Video for most of these. Check it against the file, then confirm several at once.' },
  { value: 'Proposed', label: 'To confirm', explanation: 'prdb names one Video for each file, without being certain enough to file it unasked.' },
  { value: 'Candidates', label: 'Several matches', explanation: 'More than one Video fits equally well. Choose the right one for each file.' },
  { value: 'Library', label: 'Library conflicts', explanation: 'These files meet something the Library already holds or has recorded.' },
  { value: 'NoMatch', label: 'No match', explanation: 'prdb names no Video for these files, or their quality could not be read. They are not counted as waiting. prdb is asked again regularly about the ones it did not know, and a file it names a Video for leaves this list by itself.' },
]

type Feedback = { tone: 'notice' | 'error'; text: string }

export function ReviewQueueScreen() {
  const queries = useQueryClient()
  const { parameters, page, change, goTo } = useListAddress()
  const shown = choice<Shown>(parameters.get('group'), groups.map((group) => group.value), '')
  const download = parameters.get('download') || undefined
  const file = parameters.get('file') || undefined
  const back = returnPage(parameters.get('from'))
  const openId = parameters.get('entry')
  const [selected, setSelected] = useState<string[]>([])
  const [feedback, setFeedback] = useState<Feedback | null>(null)
  const [deleteConfirmation, setDeleteConfirmation] = useState<ReviewSelectionPreview | null>(null)
  useEffect(() => setSelected([]), [page, shown, download, file])

  const queue = useQuery({
    queryKey: ['review-queue', shown, download, file, page],
    queryFn: () => readReviewQueue({ group: shown || undefined, download, file, page }),
    placeholderData: keepPreviousData,
  })
  /**
   * After a decision about these files. An open one hands over to the file after
   * it, so that a run of single decisions does not go back to the list between.
   */
  const decided = async (ids: string[]) => {
    setSelected([])
    if (openId && ids.includes(openId)) {
      const listed = queue.data?.entries ?? []
      const next = listed.slice(listed.findIndex((entry) => entry.id === openId)).find((entry) => !ids.includes(entry.id))
      change({ entry: next?.id ?? null }, { replace: true, keepPage: true })
    }
    await Promise.all([
      queries.invalidateQueries({ queryKey: ['review-queue'] }),
      queries.invalidateQueries({ queryKey: ['review-queue-count'] }),
      queries.invalidateQueries({ queryKey: ['catalogue'] }),
      queries.invalidateQueries({ queryKey: ['library'] }),
      queries.invalidateQueries({ queryKey: activityKey }),
      queries.invalidateQueries({ queryKey: ['dashboard'] }),
    ])
  }
  const failed = (error: unknown) => setFeedback({ tone: 'error', text: messageOf(error) })
  const confirm = useMutation({
    mutationFn: (entries: ReviewQueueEntry[]) => confirmReviewProposals(
      entries.flatMap((entry) => entry.video ? [{ arrivingFileId: entry.id, videoId: entry.video.id }] : [])),
    onSuccess: async (answer, asked) => {
      setFeedback(confirmed(answer))
      const refused = new Set(answer.refused.map((refusal) => refusal.arrivingFileId))
      await decided(asked.map((entry) => entry.id).filter((id) => !refused.has(id)))
    },
    onError: failed,
  })
  const dismiss = useMutation({
    mutationFn: dismissReviewEntries,
    onSuccess: async (answer, ids) => {
      setFeedback({ tone: answer.outcome === 'Dismissed' ? 'notice' : 'error', text: answer.detail })
      await decided(answer.outcome === 'Dismissed' ? ids : [])
    },
    onError: failed,
  })
  const previewDelete = useMutation({
    mutationFn: previewReviewDelete,
    onSuccess: (answer) => {
      if (answer.outcome === 'Ready') setDeleteConfirmation(answer)
      else setFeedback({ tone: 'error', text: answer.detail })
    },
    onError: failed,
  })
  const remove = useMutation({
    mutationFn: deleteReviewEntries,
    onSuccess: async (answer, ids) => {
      setDeleteConfirmation(null)
      setFeedback({ tone: answer.outcome === 'Deleted' ? 'notice' : 'error', text: answer.detail })
      await decided(answer.outcome === 'Deleted' ? ids : [])
    },
    onError: (error) => {
      // The message is on the page, which the dialog covers.
      setDeleteConfirmation(null)
      failed(error)
    },
  })

  const data = queue.data
  const entries = data?.entries ?? []
  const pages = data ? readPaged(data).pages : 1
  const waiting = data ? Number(data.counts.proposed) + Number(data.counts.candidates) + Number(data.counts.library) : 0
  const noMatch = Number(data?.counts.noMatch ?? 0)
  const countOf = (group: Shown) => {
    if (!data) return null
    if (group === '') return download ? waiting + noMatch : waiting
    return { Proposed: Number(data.counts.proposed), Candidates: Number(data.counts.candidates), Library: Number(data.counts.library), NoMatch: noMatch }[group]
  }
  // Rows of the list being left stay on the screen until the next one arrives,
  // and nothing may be decided about them under the new list's heading.
  const busy = queue.isPlaceholderData || confirm.isPending || dismiss.isPending || previewDelete.isPending || remove.isPending

  // What is confirmed together is what one press selects. Only a list without
  // any of it offers its whole page instead.
  const proposed = entries.filter(isProposal)
  const selectable = (proposed.length > 0 ? proposed : entries).map((entry) => entry.id)
  const allSelected = selectable.length > 0 && selectable.every((id) => selected.includes(id))
  const chosen = entries.filter((entry) => selected.includes(entry.id))
  const canConfirm = chosen.length > 0 && chosen.every(isProposal)

  const show = (id: string | null) => {
    const next = new URLSearchParams(parameters)
    if (id) next.set('entry', id)
    else next.delete('entry')
    return `?${next}`
  }
  const active = groups.find((group) => group.value === shown)!

  return <main className={styles.screen} aria-busy={queue.isFetching}>
    {back && <ReturnLink to={back.to}>← {back.label}</ReturnLink>}
    <header className={styles.heading}>
      <h1>Review queue</h1>
      {data && !file && <span className={styles.quiet}>{waiting} waiting</span>}
    </header>

    {!file && <div className={styles.reviewGroups} role="group" aria-label="Which files to show">
      {groups.map(({ value, label }) => <button
        aria-pressed={shown === value}
        className={value === 'NoMatch' ? styles.reviewGroupApart : undefined}
        key={value}
        onClick={() => { setFeedback(null); change({ group: value, entry: null }) }}
        type="button"
      >{download && value === '' ? 'All' : label} <span>{countOf(value) ?? ''}</span></button>)}
    </div>}
    <p className={styles.reviewLede}>
      {file
        ? <>Showing the file from this Video. <Link to="/review-queue">Show the whole queue</Link></>
        : download
        ? <>Only the files of one Download are shown. <Link to="/review-queue">Show the whole queue</Link></>
        : active.explanation}
    </p>

    {entries.length > 0 && <div className={styles.selectionBar}>
      <label className={styles.selectAll}>
        <SelectionCheckbox
          ariaLabel={proposed.length > 0 ? 'Select every proposed match on this page' : 'Select every file on this page'}
          checked={allSelected}
          disabled={busy}
          indeterminate={!allSelected && chosen.length > 0}
          onChange={() => setSelected(allSelected ? [] : selectable)}
        />
        {proposed.length > 0 ? `Select ${proposed.length} proposal${proposed.length === 1 ? '' : 's'}` : 'Select page'}
      </label>
      <span className={styles.selectionCount} role="status">{chosen.length} selected</span>
      {chosen.length > 0 && <>
        <button type="button" className={styles.clearSelection} disabled={busy} onClick={() => setSelected([])}>Clear</button>
        {!canConfirm && proposed.length > 0 && <span className={styles.quiet}>Only proposed matches can be confirmed together.</span>}
        <div className={styles.selectionActions}>
          {canConfirm && <button className={`${styles.button} ${styles.confirmButton}`} disabled={busy} onClick={() => confirm.mutate(chosen)} type="button">
            {confirm.isPending ? 'Confirming…' : `Confirm ${chosen.length}`}
          </button>}
          <button className={styles.button} disabled={busy} onClick={() => dismiss.mutate(chosen.map((entry) => entry.id))} type="button">
            {dismiss.isPending ? 'Dismissing…' : 'Dismiss'}
          </button>
          <button className={`${styles.button} ${styles.dangerButton}`} disabled={busy} onClick={() => previewDelete.mutate(chosen.map((entry) => entry.id))} type="button">
            {previewDelete.isPending ? 'Checking files…' : 'Delete…'}
          </button>
        </div>
      </>}
    </div>}

    {feedback && <p className={feedback.tone === 'error' ? styles.error : styles.notice} role="status">{feedback.text}</p>}
    {queue.isError && <p className={styles.error} role="alert">The Review Queue could not be read.</p>}
    {data && !queue.isPlaceholderData && <PageNotice page={page} pages={pages} />}
    {data && !queue.isPlaceholderData && page <= pages && entries.length === 0 && <div className={styles.empty}>
      <strong>{file ? 'This file is no longer in the Review queue.' : waiting === 0 && shown !== 'NoMatch' ? 'Nothing is waiting for you.' : 'No files here.'}</strong>
      {shown === '' && noMatch > 0 && <p>{noMatch} file{noMatch === 1 ? ' has' : 's have'} no match at prdb. <Link to="?group=NoMatch">Show {noMatch === 1 ? 'it' : 'them'}</Link></p>}
      {shown !== '' && waiting > 0 && <p><Link to="/review-queue">Show everything waiting for you</Link></p>}
      {waiting === 0 && !file && <p><Link to="/library">View Library</Link> · <Link to="/status">Check Status</Link></p>}
    </div>}

    <ol className={styles.reviewList}>
      {entries.map((entry) => <li key={entry.id}>
        {entry.id === openId
          ? <ReviewDetail
            entry={entry}
            busy={busy}
            closeTo={show(null)}
            onChanged={() => decided([entry.id])}
            onDelete={() => previewDelete.mutate([entry.id])}
            onDismiss={() => dismiss.mutate([entry.id])}
            onFeedback={setFeedback}
          />
          : <ReviewRow
            entry={entry}
            busy={busy}
            openTo={show(entry.id)}
            selected={selected.includes(entry.id)}
            onConfirm={() => confirm.mutate([entry])}
            onSelect={() => setSelected((held) => held.includes(entry.id) ? held.filter((id) => id !== entry.id) : [...held, entry.id])}
          />}
      </li>)}
    </ol>

    {data && <Pager busy={queue.isFetching} goTo={goTo} page={page} pages={pages} />}

    {deleteConfirmation && <ConfirmationDialog
      title="Delete video files permanently?"
      confirmLabel={remove.isPending ? 'Deleting…' : `Delete ${deleteConfirmation.files.length} file${deleteConfirmation.files.length === 1 ? '' : 's'}`}
      busy={remove.isPending}
      danger
      onCancel={() => setDeleteConfirmation(null)}
      onConfirm={() => remove.mutate(deleteConfirmation.files.map((file) => file.id))}
    >
      <p>This cannot be undone. The files will be removed from disk and the acts recorded in the Operation Log.</p>
      <p className={styles.dialogSummary}><strong>{formatBytes(deleteConfirmation.files.reduce((total, file) => total + Number(file.sizeBytes), 0))}</strong> across {deleteConfirmation.files.length} selected file{deleteConfirmation.files.length === 1 ? '' : 's'}.</p>
      <ul className={styles.confirmationList}>
        {deleteConfirmation.files.map((file) => <li key={file.id}><strong>{file.fileName}</strong><span>{formatBytes(file.sizeBytes)}</span><code>{file.path}</code></li>)}
      </ul>
    </ConfirmationDialog>}
  </main>
}

/**
 * One file beside the Video prdb proposes for it: enough on one row to say yes
 * without opening anything, because that is what is done with most of them.
 */
function ReviewRow({ entry, selected, busy, openTo, onSelect, onConfirm }: {
  entry: ReviewQueueEntry
  selected: boolean
  busy: boolean
  openTo: string
  onSelect: () => void
  onConfirm: () => void
}) {
  const proposal = isProposal(entry)
  return <article className={`${styles.reviewRow} ${selected ? styles.reviewRowSelected : ''}`}>
    <SelectionCheckbox ariaLabel={`Select ${entry.fileName}`} checked={selected} disabled={busy} onChange={onSelect} />
    {entry.video && <div className={styles.reviewRowArtwork}>
      {entry.video.artworkId != null
        ? <Artwork videoId={entry.video.artworkId} title={entry.video.title} frameClassName={styles.reviewArtwork} imageClassName={styles.reviewArtworkImage} absentClassName={styles.reviewArtworkAbsent} />
        : <span className={`${styles.reviewArtwork} ${styles.reviewArtworkAbsent}`}>No artwork</span>}
    </div>}
    <div className={styles.reviewRowBody}>
      {entry.video && <div className={styles.reviewTitle}>
        <h2><Link preventScrollReset to={openTo}>{entry.video.title}</Link></h2>
        <p>{[entry.video.site, entry.video.releaseDate ? formatDate(entry.video.releaseDate) : null].filter(Boolean).join(' · ')}</p>
      </div>}
      <div className={styles.reviewRowFile}>
        {entry.video ? <strong>{entry.fileName}</strong> : <h2><Link preventScrollReset to={openTo}>{entry.fileName}</Link></h2>}
        <p>{fileFacts(entry)}</p>
      </div>
      <RuntimeComparison entry={entry} />
      <ContactSheet entry={entry} />
    </div>
    <div className={styles.reviewRowActions}>
      <div className={styles.reviewMatch}>
        <span className={`${styles.badge} ${proposal ? styles.proposalBadge : styles.reasonBadge}`}>{standing(entry)}</span>
        {proposal && entry.matchedBy && <small>by {matchedByLabel(entry.matchedBy)}</small>}
        {proposal && entry.filedFile && <small className={styles.reviewRowWarning}>Already in Library at {entry.filedFile.quality}</small>}
        {entry.video?.catalogueNotice && <small className={styles.reviewRowWarning}>No longer available at prdb</small>}
      </div>
      {proposal && <button aria-label={`Confirm ${entry.fileName} as ${entry.video!.title}`} className={`${styles.button} ${styles.primaryButton}`} disabled={busy} onClick={onConfirm} type="button">Confirm</button>}
      <Link className={styles.button} preventScrollReset to={openTo}>{proposal ? 'Details' : entry.group === 'Candidates' ? 'Choose Video' : entry.actingAction === 'FileAs' ? 'Search prdb' : 'Decide'}</Link>
    </div>
  </article>
}

function RuntimeComparison({ entry }: { entry: ReviewQueueEntry }) {
  return <dl className={styles.runtimes} aria-label="Runtime comparison">
    <div><dt>File</dt><dd>{entry.runtimeSeconds != null ? formatDuration(Number(entry.runtimeSeconds)) : 'Unknown'}</dd></div>
    {entry.video && <div><dt>prdb</dt><dd>{consensus(entry.video) ?? 'Unknown'}</dd></div>}
  </dl>
}

function ReviewDetail({
  entry,
  busy,
  closeTo,
  onChanged,
  onDelete,
  onDismiss,
  onFeedback,
}: {
  entry: ReviewQueueEntry
  busy: boolean
  closeTo: string
  onChanged: () => Promise<void>
  onDelete: () => void
  onDismiss: () => void
  onFeedback: (feedback: Feedback) => void
}) {
  const [confirmation, setConfirmation] = useState<'Replace' | 'FileAsOnlyCopy' | null>(null)
  const [showPicker, setShowPicker] = useState(entry.video == null)
  const act = useMutation({
    mutationFn: async (video?: ReviewVideo) => {
      if (entry.actingAction === 'FileAs' && video) return fileReviewAs(entry.id, video.id)
      if (entry.actingAction === 'Replace') return replaceFromReview(entry.id)
      if (entry.actingAction === 'FileAsOnlyCopy') return fileOnlyCopyFromReview(entry.id)
      return null
    },
    onSuccess: async (answer) => {
      setConfirmation(null)
      if (!answer) return
      const decided = answer.outcome === 'QueuedForFiling' || answer.outcome === 'QueuedForReplacement'
      onFeedback({ tone: decided ? 'notice' : 'error', text: answer.detail })
      if (decided) await onChanged()
    },
    onError: (error) => {
      setConfirmation(null)
      onFeedback({ tone: 'error', text: messageOf(error) })
    },
  })
  return <article className={`${styles.panel} ${styles.reviewDetail}`}>
    <header className={styles.reviewDetailHeader}>
      <span className={`${styles.badge} ${isProposal(entry) ? styles.proposalBadge : styles.reasonBadge}`}>{standing(entry)}</span>
      <Link className={styles.button} preventScrollReset to={closeTo}>Close</Link>
    </header>

    <section className={styles.reviewVisuals}>
      <div>
        <span className={styles.comparisonLabel}>Local file · five moments</span>
        <ContactSheet entry={entry} />
      </div>
      <div>
        <span className={styles.comparisonLabel}>prdb artwork</span>
        {entry.video?.artworkId != null
          ? <Artwork videoId={entry.video.artworkId} title={entry.video.title} frameClassName={styles.reviewArtwork} imageClassName={styles.reviewArtworkImage} absentClassName={styles.reviewArtworkAbsent} />
          : <span className={`${styles.reviewArtwork} ${styles.reviewArtworkAbsent}`}>No identified Video</span>}
      </div>
    </section>

    <RuntimeComparison entry={entry} />
    <section className={styles.identityComparison}>
      <div>
        <span className={styles.comparisonLabel}>What arrived</span>
        <h2>{entry.fileName}</h2>
        <dl className={styles.comparisonFacts}>
          <ComparisonFact label="Folder">{parentDirectoryName(entry.path)}</ComparisonFact>
          <ComparisonFact label="File">{[entry.quality, entry.width && entry.height ? `${entry.width}×${entry.height}` : null, entry.videoCodec ? codecLabel(entry.videoCodec) : null, formatBytes(entry.sizeBytes)].filter(Boolean).join(' · ')}</ComparisonFact>
          <ComparisonFact label="Release">{entry.release}</ComparisonFact>
          <ComparisonFact label="Download">{entry.download?.name ?? "Existing collection"}</ComparisonFact>
          <ComparisonFact label="Indexer">{entry.indexer}</ComparisonFact>
        </dl>
      </div>
      <div>
        <span className={styles.comparisonLabel}>What prdb proposes</span>
        <h2>{entry.video?.title ?? 'No Video identified'}</h2>
        {entry.video?.catalogueNotice && <p>{entry.video.catalogueNotice}</p>}
        <dl className={styles.comparisonFacts}>
          <ComparisonFact label="Site">{entry.video?.site ?? 'Unknown'}</ComparisonFact>
          <ComparisonFact label="Released">{entry.video?.releaseDate ? formatDate(entry.video.releaseDate) : 'Unknown'}</ComparisonFact>
          <ComparisonFact label="Identification">{entry.confidence ? `${confidenceLabel(entry.confidence)}${entry.matchedBy ? ` · by ${matchedByLabel(entry.matchedBy)}` : ''}` : 'None'}</ComparisonFact>
        </dl>
      </div>
    </section>

    <p className={styles.identificationCallout}>
      <strong>{standing(entry)}</strong>
      <span>{explanationOf(entry)}</span>
    </p>

    {automaticIdentification[entry.automaticIdentification] && (
      <p className={styles.identificationCallout}>
        <strong>Automatic identification</strong>
        <span>{automaticIdentification[entry.automaticIdentification]}</span>
      </p>
    )}

    {entry.pictures.length > 0 && (
      <FilePictures pictures={entry.pictures} />
    )}

    {entry.probeError && <p className={styles.error}>Probe: {entry.probeError}</p>}
    {entry.filedFile && <div className={styles.filedComparison}><span>Filed copy</span><code>{entry.filedFile.path}</code><small>{entry.filedFile.quality} · {formatBytes(entry.filedFile.sizeBytes)}</small></div>}

    {entry.actingAction === 'FileAs' && showPicker && <Picker idPrefix={entry.id} candidates={entry.candidates} disabled={act.isPending} onPick={(video) => act.mutate(video)} />}

    {confirmation === 'Replace' && entry.filedFile && <ConfirmationDialog
      title="Replace the filed copy?"
      confirmLabel={act.isPending ? 'Replacing…' : 'Replace filed copy'}
      busy={act.isPending}
      danger
      onCancel={() => setConfirmation(null)}
      onConfirm={() => act.mutate(undefined)}
    >
      <p>The arriving file will replace the Library copy. The operation will be verified and recorded.</p>
      <dl className={styles.dialogDefinition}>
        <dt>Filed copy</dt><dd><code>{entry.filedFile.path}</code><span>{entry.filedFile.quality} · {formatBytes(entry.filedFile.sizeBytes)}</span></dd>
        <dt>Arriving file</dt><dd><code>{entry.path}</code><span>{entry.quality ?? 'Unknown quality'} · {formatBytes(entry.sizeBytes)}</span></dd>
      </dl>
    </ConfirmationDialog>}
    {confirmation === 'FileAsOnlyCopy' && <ConfirmationDialog
      title="File this as the only copy?"
      confirmLabel={act.isPending ? 'Filing…' : 'File as only copy'}
      busy={act.isPending}
      onCancel={() => setConfirmation(null)}
      onConfirm={() => act.mutate(undefined)}
    >
      <p>The recorded Library directory is missing. This will correct the record and file the arriving file as the only copy.</p>
      <code className={styles.dialogPath}>{entry.path}</code>
    </ConfirmationDialog>}

    <footer className={styles.reviewDecisionBar}>
      <details className={styles.reviewPathDetails}>
        <summary>File path</summary>
        <span className={styles.pathValue}><code>{entry.path}</code><CopyButton value={entry.path} /></span>
      </details>
      <button className={styles.button} disabled={busy || act.isPending} onClick={onDismiss}>Dismiss</button>
      <button className={`${styles.button} ${styles.dangerButton}`} disabled={busy || act.isPending} onClick={onDelete}>Delete file…</button>
      {entry.actingAction === 'FileAs' && entry.video && <button className={styles.button} disabled={act.isPending} onClick={() => setShowPicker((shown) => !shown)}>{showPicker ? 'Hide search' : 'Search another Video'}</button>}
      {entry.actingAction === 'FileAs' && entry.video && <button className={`${styles.button} ${styles.primaryButton}`} disabled={act.isPending} onClick={() => act.mutate(entry.video!)}>{act.isPending ? 'Confirming…' : 'Confirm this Video'}</button>}
      {entry.actingAction && entry.actingAction !== 'FileAs' && <button className={`${styles.button} ${styles.primaryButton}`} disabled={act.isPending} onClick={() => setConfirmation(entry.actingAction as 'Replace' | 'FileAsOnlyCopy')}>
        {entry.actingAction === 'Replace' ? 'Replace filed copy…' : 'File as only copy…'}
      </button>}
    </footer>
  </article>
}

/**
 * ADR 0053 has one bounded decode per file looked at. A list shows many files,
 * so the sheets take turns: only rows near the screen ask, two at a time, which
 * also leaves the browser connections for the decision itself.
 */
const decodesAtOnce = 2
const decodesWaiting: (() => void)[] = []
let decodesRunning = 0

function takeDecodeTurn(start: () => void): () => void {
  let state: 'waiting' | 'running' | 'left' = 'waiting'
  const run = () => {
    state = 'running'
    decodesRunning += 1
    start()
  }
  if (decodesRunning < decodesAtOnce) run()
  else decodesWaiting.push(run)

  return () => {
    if (state === 'waiting') decodesWaiting.splice(decodesWaiting.indexOf(run), 1)
    if (state === 'running') {
      decodesRunning -= 1
      decodesWaiting.shift()?.()
    }
    state = 'left'
  }
}

function ContactSheet({ entry }: { entry: ReviewQueueEntry }) {
  const frame = useRef<HTMLSpanElement>(null)
  const [enlarged, setEnlarged] = useState(false)
  const [near, setNear] = useState(false)
  const [turn, setTurn] = useState(false)
  const [outcome, setOutcome] = useState<'pending' | 'shown' | 'failed'>('pending')
  const readable = entry.isOnDisk && entry.runtimeSeconds != null

  useEffect(() => {
    if (!frame.current) return
    const observer = new IntersectionObserver(([seen]) => setNear(seen.isIntersecting), { rootMargin: '200px' })
    observer.observe(frame.current)
    return () => observer.disconnect()
  }, [readable])

  useEffect(() => {
    if (!near || !readable || outcome !== 'pending') return
    const leave = takeDecodeTurn(() => setTurn(true))
    return () => {
      leave()
      setTurn(false)
    }
  }, [near, readable, outcome])

  if (!readable || outcome === 'failed') {
    return <span className={styles.contactSheetAbsent}>{entry.isOnDisk ? 'Visual preview unavailable' : 'File missing'}</span>
  }

  return <span className={styles.frames} ref={frame} tabIndex={enlarged ? 0 : undefined}>
    <button
      className={styles.contactSheet}
      type="button"
      aria-pressed={enlarged}
      aria-label={`Enlarge five frames from ${entry.fileName} · 10% 30% 50% 70% 90%`}
      title={enlarged ? 'Show all five frames' : 'Enlarge five frames'}
      disabled={outcome !== 'shown'}
      onClick={() => setEnlarged(!enlarged)}
    >
      {(turn || outcome === 'shown') && <img src={reviewContactSheetUrl(entry.id)} alt={`Five frames sampled from ${entry.fileName}`} onLoad={() => setOutcome('shown')} onError={() => setOutcome('failed')} />}
      {outcome === 'shown' && <span aria-hidden="true"><small>10%</small><small>30%</small><small>50%</small><small>70%</small><small>90%</small></span>}
    </button>
  </span>
}

function ComparisonFact({ label, children }: { label: string; children: React.ReactNode }) {
  return <div><dt>{label}</dt><dd>{children}</dd></div>
}

function Picker({ idPrefix, candidates, disabled, onPick }: { idPrefix: string; candidates: ReviewVideo[]; disabled: boolean; onPick: (video: ReviewVideo) => void }) {
  const generatedId = useId().replaceAll(':', '')
  const inputId = `review-video-search-${idPrefix}`
  const listboxId = `review-video-results-${generatedId}`
  const [search, setSearch] = useState('')
  const [query, setQuery] = useState('')
  const [activeIndex, setActiveIndex] = useState(-1)
  const [filter, setFilter] = useState<CatalogueVideoFilter>('All')
  const scroll = useRef<HTMLDivElement>(null)
  const [scrolled, setScrolled] = useState(false)

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setQuery(search.trim())
    }, 350)
    return () => window.clearTimeout(timer)
  }, [search])

  const live = query.length >= 2
  const waitingForQuery = search.trim() !== query
  const results = useInfiniteQuery({
    queryKey: ['review-video-search', query],
    queryFn: ({ signal, pageParam }) => searchReviewVideos(query, undefined, pageParam, signal),
    initialPageParam: 1,
    getNextPageParam: (last, _, requested) => nextPage(last, requested, last.videos.length),
    select: ({ pages }) => gridData(pages, (data) => data.videos),
    enabled: live && !waitingForQuery,
    staleTime: 60_000,
  })
  const loaded = waitingForQuery || (search.trim().length > 0 && search.trim().length < 2)
    ? []
    : live ? results.data?.items ?? [] : candidates
  const total = live ? results.data?.total ?? 0 : candidates.length

  // prdb knows nothing of local holdings. Check loaded results in batches
  // the size of one search page. A sparse filter must not drain the remote
  // request budget by automatically fetching pages without any matches.
  const batches: string[][] = []
  for (let i = 0; i < loaded.length; i += 20) batches.push(loaded.slice(i, i + 20).map((video) => video.id))
  const reads = useQueries({
    queries: batches.map((ids) => ({
      queryKey: [...activityKey, 'picker', ids],
      queryFn: ({ signal }: { signal: AbortSignal }) => readVideoActivity(ids, signal),
      staleTime: 60_000,
      refetchOnWindowFocus: false,
    })),
  })
  const states = new Map(reads.flatMap((read) => read.data ?? []).map((row) => [row.prdbId, row]))
  const videos = filter === 'All' ? loaded : loaded.filter(({ id }) => {
    const row = states.get(id)
    if (!row) return false
    if (filter === 'Held') return row.heldQualities.length > 0
    if (filter === 'Outstanding') return Boolean(row.activeDownloadId)
    return row.heldQualities.length === 0 && !row.activeDownloadId
  })
  const lastStart = results.data?.starts.at(-1)?.index ?? 0
  const lastVisible = filter === 'All' || loaded.slice(lastStart).some((row) => videos.includes(row))
  useEffect(() => { setActiveIndex(-1); setScrolled(false) }, [search, filter])

  const moveActive = (direction: 1 | -1) => {
    if (videos.length === 0) return
    // Let the next batch arrive instead of wrapping to the first result.
    if (live && direction === 1 && activeIndex === videos.length - 1 && results.hasNextPage) {
      if (!results.isFetching && !results.isError) void results.fetchNextPage({ cancelRefetch: false })
      return
    }
    setActiveIndex((held) => {
      const next = held < 0 ? (direction > 0 ? 0 : videos.length - 1) : (held + direction + videos.length) % videos.length
      window.requestAnimationFrame(() => document.getElementById(`${listboxId}-${next}`)?.scrollIntoView({ block: 'nearest' }))
      return next
    })
  }

  return <section className={styles.picker} aria-label="Choose a prdb video">
    <div className={styles.pickerHeading}>
      <div>
        <label htmlFor={inputId}>File as a prdb video</label>
        <span>Search prdb by title or Actor. Choose the Video this file belongs to; fab will then check whether it can be filed.</span>
      </div>
      {loaded.length > 0 && <span className={styles.quiet}>{live ? `${loaded.length} of ${total} loaded` : `${total} suggested`}</span>}
    </div>
    <input
      id={inputId}
      name={`video-search-${idPrefix}`}
      type="search"
      autoComplete="off"
      className={`${styles.field} ${styles.videoSearch}`}
      role="combobox"
      aria-autocomplete="list"
      aria-controls={listboxId}
      aria-expanded={videos.length > 0}
      aria-activedescendant={activeIndex >= 0 ? `${listboxId}-${activeIndex}` : undefined}
      placeholder="Search prdb videos"
      value={search}
      onChange={(event) => setSearch(event.target.value)}
      onKeyDown={(event) => {
        if (event.key === 'ArrowDown') { event.preventDefault(); moveActive(1) }
        else if (event.key === 'ArrowUp') { event.preventDefault(); moveActive(-1) }
        else if (event.key === 'Enter' && activeIndex >= 0 && videos[activeIndex]) {
          event.preventDefault()
          // The result buttons are disabled while a choice is being sent; Enter
          // has to hold back by itself, or a second Video is assigned as well.
          if (!disabled && !event.repeat) onPick(videos[activeIndex])
        }
        else if (event.key === 'Escape') { setSearch(''); setQuery('') }
      }}
    />

    {loaded.length > 0 && <div className={styles.pickerFilters}>
      <VideoFilters nested filter={filter} choose={setFilter} />
      {scrolled && <button className={styles.button} type="button" onClick={() => {
        scroll.current?.scrollTo({ top: 0 })
        setActiveIndex(-1)
        document.getElementById(inputId)?.focus()
      }}>↑ Back to search</button>}
    </div>}
    <div className={styles.pickerStatus} role="status" aria-live="polite">
      {waitingForQuery ? 'Waiting to search…' : search.trim().length === 1 ? 'Type one more character to search.' : results.isFetching ? 'Searching prdb…' : results.isError && !results.isFetchNextPageError ? 'prdb could not be searched. Try again.' : live && total === 0 ? 'No videos matched this search.' : !live && candidates.length === 0 ? 'No suggested matches. Search prdb to choose the video.' : ''}
      {filter !== 'All' && loaded.length > 0 && (reads.some((read) => read.isError)
        ? ' Some local statuses could not be read.'
        : reads.some((read) => read.isPending) ? ' Checking local status…'
          : ` ${videos.length} matching among ${loaded.length} loaded videos.`)}
    </div>

    {loaded.length > 0 && <div className={styles.pickerScroll} key={`${query}:${filter}`} ref={scroll}
      onScroll={(event) => setScrolled(event.currentTarget.scrollTop > event.currentTarget.clientHeight)}>
      <div className={styles.pickerResults} id={listboxId} role="listbox" aria-label="prdb video results">
        {videos.map((video, index) => <button
          className={`${styles.candidate} ${index === activeIndex ? styles.candidateActive : ''}`}
          disabled={disabled}
          id={`${listboxId}-${index}`}
          key={video.id}
          onClick={() => onPick(video)}
          onMouseMove={(event) => {
            // WebKit can deliver a stationary mousemove as the keyboard scrolls a new row under the pointer.
            if (event.movementX || event.movementY) setActiveIndex(index)
          }}
          role="option"
          aria-selected={index === activeIndex}
          tabIndex={-1}
          type="button"
        >
          {video.artworkId != null
            ? <Artwork videoId={video.artworkId} title={video.title} frameClassName={styles.candidateArtwork} imageClassName={styles.candidateImage} absentClassName={styles.candidateArtworkAbsent} />
            : <span className={styles.candidateArtwork}><span className={styles.candidateArtworkAbsent} aria-hidden="true">▤</span></span>}
          <span className={styles.candidateBody}>
            <strong>{video.title}</strong>
            {states.get(video.id)?.heldQualities.length ? <span>In Library · {states.get(video.id)?.heldQualities.join(', ')}</span> : null}
            {states.get(video.id)?.activeDownloadId && <span>{downloadLabel(states.get(video.id)!)}</span>}
            <span>{[video.site, video.releaseDate ? formatDate(video.releaseDate) : null, video.consensusRuntimeMs != null ? `${formatDuration(Math.round(Number(video.consensusRuntimeMs) / 1000))} consensus` : null].filter(Boolean).join(' · ') || 'No additional details'}</span>
          </span>
          <span className={styles.candidateAction}>File as this video</span>
        </button>)}
      </div>
      {live && <LoadMore nested manual={!lastVisible} query={results} label="videos" />}
    </div>}
  </section>
}

function SelectionCheckbox({ ariaLabel, checked, disabled = false, indeterminate = false, onChange }: { ariaLabel: string; checked: boolean; disabled?: boolean; indeterminate?: boolean; onChange: () => void }) {
  const input = useRef<HTMLInputElement>(null)
  useEffect(() => {
    if (input.current) input.current.indeterminate = indeterminate
  }, [indeterminate])
  return <input ref={input} className={styles.checkbox} aria-label={ariaLabel} type="checkbox" checked={checked} disabled={disabled} onChange={onChange} />
}

function CopyButton({ value }: { value: string }) {
  const [label, setLabel] = useState('Copy')
  const copy = async () => {
    try {
      await navigator.clipboard.writeText(value)
      setLabel('Copied')
      window.setTimeout(() => setLabel('Copy'), 1500)
    } catch {
      setLabel('Copy failed')
    }
  }
  return <button type="button" className={styles.copyButton} onClick={() => void copy()}>{label}</button>
}

function formatBytes(value: number | string) {
  const bytes = Number(value)
  if (bytes >= 1024 ** 3) return `${(bytes / 1024 ** 3).toFixed(bytes >= 10 * 1024 ** 3 ? 1 : 2)} GiB`
  return `${(bytes / 1024 ** 2).toFixed(1)} MiB`
}

function formatDuration(seconds: number) {
  const whole = Math.max(0, Math.round(seconds))
  const hours = Math.floor(whole / 3600)
  const minutes = Math.floor((whole % 3600) / 60)
  const remainder = whole % 60
  return hours > 0 ? `${hours}:${String(minutes).padStart(2, '0')}:${String(remainder).padStart(2, '0')}` : `${minutes}:${String(remainder).padStart(2, '0')}`
}

function codecLabel(codec: string) {
  const labels: Record<string, string> = { h264: 'H.264', hevc: 'HEVC', h265: 'HEVC', av1: 'AV1', vp9: 'VP9' }
  return labels[codec.toLowerCase()] ?? codec.toUpperCase()
}

/**
 * What ADR 0062's evidence made of this file, said plainly.
 *
 * Not shown at all where it succeeded or where prdb answered for itself: what a
 * person in the Review Queue needs is the reason the automatic path did *not*
 * take this file off their list, and a line saying it worked would be a line
 * about a file that is not here.
 */
const automaticIdentification: Record<string, string | null> = {
  Assigned: null,
  NotNeeded: null,
  NoEvidence: 'No published preview matches this file’s osHash. Preview evidence could not identify it.',
  Conflicting:
    'Previews with this file’s osHash point to different Videos. Review the candidates below and choose the correct Video.',
  OutsideTheCandidates:
    'A preview with this file’s osHash points to a Video outside prdb’s candidates. It was not used for automatic identification.',
  WaitingForTheCatalogue:
    'A preview with this file’s osHash identifies a Video whose details have not synced yet. Identification is waiting for those Catalogue details.',
}

/**
 * The pictures other people made from this exact file.
 *
 * Context while a person decides, and never a control: clicking one says
 * nothing about which Video the file is, and choosing a Video is still the
 * deliberate act below that becomes a Confirmed Assignment.
 */
function FilePictures({ pictures }: { pictures: ReviewQueueEntry['pictures'] }) {
  return (
    <figure className={styles.filePictures}>
      <figcaption>User Previews matching this file’s osHash</figcaption>
      <div>
        {pictures.map((picture) => (
          <img
            alt=""
            key={picture.prdbId}
            loading="lazy"
            src={`/api/previews/${picture.prdbId}/${picture.version}/image`}
          />
        ))}
      </div>
    </figure>
  )
}

function isProposal(entry: ReviewQueueEntry) {
  return entry.group === 'Proposed' && entry.video != null
}

/** Where a file stands, in the words of what is asked of the person. */
function standing(entry: ReviewQueueEntry) {
  if (entry.group === 'Proposed') return entry.confidence ? confidenceLabel(entry.confidence) : 'Proposed'
  if (entry.group === 'Candidates') return `${entry.candidates.length} possible Videos`
  if (entry.reason === 'IdenticalFile') return 'Identical file in Library'
  if (entry.reason === 'Duplicate') return 'Already in Library'
  if (entry.reason === 'EntryMissing') return 'Library copy missing'
  return entry.reason === 'UnreadableQuality' ? 'Unreadable quality' : 'No match'
}

function explanationOf(entry: ReviewQueueEntry) {
  if (entry.group === 'Proposed') return 'prdb proposes this Video, but is not certain enough for the file to be filed unasked.'
  if (entry.group === 'Candidates') return 'These Videos fit equally well. Choose the one this file belongs to.'
  if (entry.reason === 'IdenticalFile') return 'An identical file is already in the Library.'
  if (entry.reason === 'Duplicate') return 'The Library already holds this Video at the same quality.'
  if (entry.reason === 'EntryMissing') return 'The recorded Library copy is no longer present on disk.'
  return entry.reason === 'UnreadableQuality'
    ? 'No quality could be read from this file, so it cannot be filed.'
    : 'prdb names no Video for this file. Search for it below if you know which one it is.'
}

function confirmed(answer: ReviewConfirmVerdict): Feedback {
  const count = Number(answer.confirmed)
  const done = count > 0 ? `${count} file${count === 1 ? '' : 's'} confirmed and queued for filing.` : ''
  if (answer.refused.length === 0) return { tone: 'notice', text: done }
  const first = answer.refused.slice(0, 3).map((refusal) => `${refusal.fileName ?? 'One entry'}: ${refusal.detail}`).join(' ')
  const more = answer.refused.length > 3 ? ` And ${answer.refused.length - 3} more.` : ''
  return { tone: 'error', text: `${done} ${answer.refused.length} not confirmed. ${first}${more}`.trim() }
}

function fileFacts(entry: ReviewQueueEntry) {
  return [
    entry.quality,
    entry.videoCodec ? codecLabel(entry.videoCodec) : null,
    formatBytes(entry.sizeBytes),
  ].filter(Boolean).join(' · ')
}

/** With its sample size, because a median of two is not a median of twelve (ADR 0031). */
function consensus(video: ReviewVideo) {
  if (video.consensusRuntimeMs == null) return null
  const files = video.consensusRuntimeFileCount == null ? '' : ` (median of ${video.consensusRuntimeFileCount})`
  return `${formatDuration(Math.round(Number(video.consensusRuntimeMs) / 1000))}${files}`
}

function confidenceLabel(confidence: string) {
  return confidence.replace(/([a-z])([A-Z])/g, '$1 $2').toLowerCase().replace(/^./, (letter) => letter.toUpperCase())
}

function matchedByLabel(matchedBy: string) {
  return matchedBy.replace(/([a-z])([A-Z])/g, '$1 $2').toLowerCase()
}

function parentDirectoryName(path: string) {
  const parts = path.replaceAll('\\', '/').split('/').filter(Boolean)
  return parts.length > 1 ? parts.at(-2) : 'No directory'
}

function formatDate(value: string) {
  return new Date(`${value}T00:00:00`).toLocaleDateString(undefined, { year: 'numeric', month: 'short', day: 'numeric' })
}

function messageOf(error: unknown) {
  return error instanceof Error ? error.message : String(error)
}
