/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The dashboard calls the API on relative /api URLs. In dev and preview, Vite forwards them to the API,
// so no CORS setup is needed locally. Override the target with API_TARGET if the API runs elsewhere.
const apiTarget = process.env.API_TARGET ?? 'http://localhost:5142'
const proxy = { '/api': { target: apiTarget, changeOrigin: true } }

export default defineConfig({
  base: process.env.VITE_DEMO ? './' : '/',
  plugins: [react()],
  server: { port: 5173, proxy },
  preview: { port: 5173, proxy },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    globals: true,
  },
})
