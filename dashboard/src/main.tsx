import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import App from './App'
import { api } from './api'
import './index.css'

async function start() {
  let banner = null
  // Demo build only (GitHub Pages): answer /api calls in the browser instead of a server.
  if (import.meta.env.VITE_DEMO) {
    const demo = await import('./demo/demoApi')
    demo.installDemoApi()
    api.productImageUrl = demo.productPhoto
    api.productImages = demo.productImages
    const { DemoBanner } = await import('./demo/DemoBanner')
    banner = <DemoBanner />
  }
  createRoot(document.getElementById('root')!).render(
    <StrictMode>
      {banner}
      <App />
    </StrictMode>,
  )
}
void start()
