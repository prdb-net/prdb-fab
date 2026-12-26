import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// ADR 0036: the build produces static assets the backend serves, so it writes
// straight into the host project's wwwroot. In development the dev server runs
// next to `dotnet run` and forwards the API to it instead.
export default defineConfig({
  plugins: [react()],
  build: {
    outDir: '../Prdb.Fab.Host/wwwroot',
    emptyOutDir: true,
    // Hashed assets are immutable. Let a UI-only release reuse the browser's
    // cached React, Router and Query code, with both scripts preloaded by Vite.
    rolldownOptions: {
      output: {
        codeSplitting: {
          groups: [{ name: 'vendor', test: /[\\/]node_modules[\\/]/ }],
        },
      },
    },
  },
  server: {
    proxy: {
      '/api': 'http://localhost:8080',
    },
  },
})
