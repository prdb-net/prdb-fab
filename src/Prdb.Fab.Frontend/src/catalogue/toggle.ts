import { useMutation, useQueryClient } from '@tanstack/react-query'

import type { AccountPreferenceVerdict } from '../api/client.ts'

/**
 * One yes-or-no about a Video, a Site or an Actor that the prdb account keeps.
 *
 * The control and the sentence explaining a refusal are drawn in different
 * places — one on the picture, the other under it — so what they share is here.
 */
export function usePreference(active: boolean, write: (desired: boolean) => Promise<AccountPreferenceVerdict>) {
  const cache = useQueryClient()
  const mutation = useMutation({
    mutationFn: () => write(!active),
    onSuccess: async (verdict) => {
      if (verdict.outcome === 'Updated') {
        await cache.invalidateQueries({ queryKey: ['catalogue'] })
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
  }
}

export type Preference = ReturnType<typeof usePreference>
