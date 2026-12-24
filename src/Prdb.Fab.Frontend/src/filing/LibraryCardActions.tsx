import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Link } from 'react-router'

import {
  deleteLibraryEntry,
  previewLibraryEntryDelete,
  type LibraryEntryDeletePreview,
  type LibraryPage,
} from '../api/client.ts'
import { MoreMenu } from '../catalogue/CardActions.tsx'
import actions from '../catalogue/CardActions.module.css'
import { prdbVideoUrl } from '../catalogue/prdb.ts'
import { videoReleasePath } from '../release/routes.ts'
import { ConfirmationDialog } from '../ui/ConfirmationDialog.tsx'
import { Icon } from '../ui/Icon.tsx'
import filing from './Filing.module.css'

type LibraryCard = LibraryPage['entries'][number]

/**
 * A Library card's own acts. They are all rare — what the card is for is the
 * page of the Entry behind it — so they are a menu and not a row of buttons.
 */
export function LibraryCardActions({ entry, returnTo }: { entry: LibraryCard; returnTo: string }) {
  const queries = useQueryClient()
  const [confirmation, setConfirmation] = useState<LibraryEntryDeletePreview | null>(null)
  const [problem, setProblem] = useState<string | null>(null)
  const preview = useMutation({
    mutationFn: () => previewLibraryEntryDelete(entry.id),
    onSuccess: (answer) => {
      if (answer.outcome === 'Ready') {
        setConfirmation(answer)
        setProblem(null)
      } else {
        setProblem(answer.detail)
      }
    },
    onError: (error) => setProblem(messageOf(error)),
  })
  const remove = useMutation({
    mutationFn: (answer: LibraryEntryDeletePreview) =>
      deleteLibraryEntry(entry.id, answer.files.map((file) => file.id)),
    onSuccess: async (answer) => {
      setConfirmation(null)
      if (answer.outcome !== 'Deleted') {
        setProblem(answer.detail)
        return
      }

      await Promise.all([
        queries.invalidateQueries({ queryKey: ['library'] }),
        queries.invalidateQueries({ queryKey: ['library-entry', entry.id] }),
        queries.invalidateQueries({ queryKey: ['catalogue'] }),
        queries.invalidateQueries({ queryKey: ['releases'] }),
        queries.invalidateQueries({ queryKey: ['operation-log'] }),
        queries.invalidateQueries({ queryKey: ['reporting-settings'] }),
      ])
    },
    onError: (error) => {
      setConfirmation(null)
      setProblem(messageOf(error))
    },
  })

  const totalBytes = confirmation?.files.reduce((total, file) => total + Number(file.sizeBytes), 0) ?? 0

  return <>
    <MoreMenu title={entry.title}>
      <Link to={videoReleasePath(entry.id, returnTo)}>
        <Icon name="search" />
        <span>Find another Release</span>
      </Link>
      <a href={prdbVideoUrl(entry.id)} rel="noreferrer" target="_blank">
        <Icon name="external" />
        <span>Open in prdb</span>
      </a>
      <button
        className={actions.dangerAction}
        disabled={preview.isPending}
        onClick={() => preview.mutate()}
        type="button"
      >
        <Icon name="delete" />
        <span>Delete Video…</span>
      </button>
    </MoreMenu>

    {problem && <span className={`${actions.error} ${actions.ownRow}`} role="alert">{problem}</span>}

    {confirmation && <ConfirmationDialog
      title={`Delete “${entry.title}” permanently?`}
      confirmLabel={remove.isPending ? 'Deleting…' : `Delete ${confirmation.files.length} file${confirmation.files.length === 1 ? '' : 's'}`}
      busy={remove.isPending}
      danger
      onCancel={() => setConfirmation(null)}
      onConfirm={() => remove.mutate(confirmation)}
    >
      <p>This cannot be undone. Every Video File will be removed from disk and recorded separately in the Operation Log. The generated sidecar and Entry Image will also be removed.</p>
      <p className={filing.dialogSummary}><strong>{formatBytes(totalBytes)}</strong> across {confirmation.files.length} Video File{confirmation.files.length === 1 ? '' : 's'}.</p>
      <ul className={filing.confirmationList}>
        {confirmation.files.map((file) => <li key={file.id}>
          <strong>{file.fileName}</strong>
          <span>{file.quality} · {formatBytes(file.sizeBytes)}</span>
          <code>{file.path}</code>
        </li>)}
      </ul>
    </ConfirmationDialog>}
  </>
}

function messageOf(error: unknown): string {
  return error instanceof Error ? error.message : 'The Library Entry could not be deleted.'
}

function formatBytes(value: number | string): string {
  const bytes = Number(value)
  if (bytes >= 1024 ** 3) return `${(bytes / 1024 ** 3).toFixed(bytes >= 10 * 1024 ** 3 ? 1 : 2)} GiB`
  return `${(bytes / 1024 ** 2).toFixed(1)} MiB`
}
