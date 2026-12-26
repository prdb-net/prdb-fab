const key = 'prdb-fab.last-backup-export'

// The browser can confirm receiving the export, but cannot tell us whether
// someone kept it. Only remember the time here, never a file name or its data.
export function rememberExport() {
  try { localStorage.setItem(key, new Date().toISOString()) } catch { /* Optional local hint. */ }
}

export function exportSummary() {
  try {
    const value = localStorage.getItem(key)
    if (value && Number.isFinite(Date.parse(value))) {
      return `Last export in this browser · ${new Date(value).toLocaleString()}`
    }
  } catch { /* Storage is optional. */ }
  return 'Manual export · Includes credentials'
}
