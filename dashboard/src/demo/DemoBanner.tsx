import { api } from '../api'
import { DEMO_ADMIN, DEMO_CUSTOMER, DEMO_PASSWORD, resetDemo } from './demoApi'

async function signInAs(email: string) {
  api.logout()
  await api.login(email, DEMO_PASSWORD)
  window.location.reload()
}

export function DemoBanner() {
  return (
    <div className="demo-banner" role="note">
      <strong>Live demo, simulated.</strong> Demo data lives in this browser only and may reset. No server, no real payments, no emails.
      <span className="demo-actions">
        <button type="button" className="secondary" onClick={() => void signInAs(DEMO_CUSTOMER)}>Sign in as demo customer</button>
        <button type="button" className="secondary" onClick={() => void signInAs(DEMO_ADMIN)}>Sign in as demo admin</button>
        <button type="button" className="secondary" onClick={() => { resetDemo(); api.logout(); window.location.reload() }}>Reset demo data</button>
      </span>
    </div>
  )
}
