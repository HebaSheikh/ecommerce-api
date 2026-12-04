import { useState } from 'react'
import { api, tokenStore } from './api'
import { LoginForm } from './LoginForm'
import { OrdersPage } from './OrdersPage'
import { ProductsPage } from './ProductsPage'
import { SummaryPage } from './SummaryPage'

const tabs = ['Summary', 'Products', 'Orders'] as const
type Tab = (typeof tabs)[number]

export default function App() {
  const [signedIn, setSignedIn] = useState(() => tokenStore.get() !== null)
  const [tab, setTab] = useState<Tab>('Summary')

  if (!signedIn) return <LoginForm onLoggedIn={() => setSignedIn(true)} />

  return (
    <div className="layout">
      <header>
        <strong>E-Commerce admin</strong>
        <nav>
          {tabs.map((t) => (
            <button key={t} className={t === tab ? 'tab active' : 'tab'} onClick={() => setTab(t)}>{t}</button>
          ))}
        </nav>
        <button className="secondary" onClick={() => { api.logout(); setSignedIn(false) }}>Sign out</button>
      </header>
      <main>
        <h1>{tab}</h1>
        {tab === 'Summary' && <SummaryPage />}
        {tab === 'Products' && <ProductsPage />}
        {tab === 'Orders' && <OrdersPage />}
      </main>
    </div>
  )
}
