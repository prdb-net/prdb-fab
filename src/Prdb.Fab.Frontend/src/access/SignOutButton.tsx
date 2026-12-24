import { useMutation, useQueryClient } from '@tanstack/react-query'

import { signOut, type AccessState } from '../api/client.ts'
import { accessStateKey } from './state.ts'
import styles from './Access.module.css'

/**
 * ADR 0010: signing out revokes the row, so the cookie it backed is worthless
 * from that moment rather than at its expiry.
 *
 * It lives on ADR 0020's Account route, beside the password it is the other
 * half of: what a session is, and how to end one.
 */
export function SignOutButton() {
  const queries = useQueryClient()

  const out = useMutation({
    mutationFn: signOut,
    onSettled: async () => {
      // Whatever happened, the answer comes from the state endpoint rather than
      // from what this call returned. It is asked before anything is dropped:
      // clearing the cache first would remove the very query AccessGate is
      // watching, and nothing would be left to ask again.
      await queries.invalidateQueries({ queryKey: accessStateKey })

      const state = queries.getQueryData<AccessState>(accessStateKey)
      if (state?.signedIn === false) {
        queries.removeQueries({
          predicate: (query) => query.queryKey[0] !== accessStateKey[0],
        })
        queries.getMutationCache().clear()
      }
    },
  })

  return (
    <button
      className={styles.signOut}
      type="button"
      onClick={() => out.mutate()}
      disabled={out.isPending}
    >
      Sign out
    </button>
  )
}
