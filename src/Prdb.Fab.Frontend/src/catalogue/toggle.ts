import { useMutation, useQueryClient } from '@tanstack/react-query'

import type { AccountPreferenceVerdict } from '../api/client.ts'
import { activityKey } from './activity.ts'

/**
 * One yes-or-no about a Video, a Site or an Actor that the prdb account keeps.
 *
 * The control and the sentence explaining a refusal are drawn in different
 * places — one on the picture, the other under it — so what they share is here.
 */
export function usePreference(
  active: boolean,
  write: (desired: boolean) => Promise<AccountPreferenceVerdict>,
  /** What this answer changes outside the Catalogue, by the first part of its query keys. */
  alsoStale: readonly string[] = [],
) {
  const cache = useQueryClient()
  const mutation = useMutation({
    mutationFn: () => write(!active),
    onSuccess: async (verdict) => {
      if (verdict.outcome === 'Updated') {
        await Promise.all([
          cache.invalidateQueries({ queryKey: ['catalogue'] }),
          cache.invalidateQueries({ queryKey: activityKey }),
          ...alsoStale.map((name) => cache.invalidateQueries({ queryKey: [name] })),
        ])
      }
    },
  })
  const verdict = mutation.data

  return {
    active,
    pending: mutation.isPending,
    problem: mutation.error?.message
      ?? (verdict && verdict.outcome !== 'Updated' ? verdict.detail : null),
    toggle: () => mutation.mutate(),
    /** The same, for a question that closes once the answer was accepted. */
    toggleThen: (accepted: () => void) => mutation.mutate(undefined, {
      onSuccess: (answer) => {
        if (answer.outcome === 'Updated') accepted()
      },
    }),
  }
}

export type Preference = ReturnType<typeof usePreference>
