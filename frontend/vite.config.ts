import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

const api = process.env.API_URL ?? 'http://localhost:5080'

// The proxy keeps the app and the API on one origin in development, which cookie auth requires.
export default defineConfig({
  // public/assets holds the game's pictures, so the hashed bundles go elsewhere.
  build: { assetsDir: 'static' },
  plugins: [react(), tailwindcss()],
  server: {
    port: Number(process.env.PORT ?? 5173),
    strictPort: true,
    proxy: {
      '/api': api,
      '/hubs': { target: api, ws: true },
    },
  },
})
