import { useCallback, useEffect, useState } from 'react'
import { api, tokenStore } from './api'
import { LoginForm } from './LoginForm'
import { OrdersPage } from './OrdersPage'
import { ProductsPage } from './ProductsPage'
import { AddressesPage, NotificationsPage, WishlistPage } from './AccountPages'
import { CartPage, MyOrdersPage, ShopPage } from './Storefront'
import { SummaryPage } from './SummaryPage'
import { ToastHost } from './ui'

const adminTabs = ['Summary', 'Products', 'Orders'] as const
const shopTabs = ['Shop', 'Wishlist', 'Cart', 'My orders', 'Addresses', 'Inbox'] as const
type Tab = (typeof adminTabs)[number] | (typeof shopTabs)[number]

export default function App() {
  const [role, setRole] = useState(() => (tokenStore.get() !== null ? (tokenStore.getRole() ?? 'Admin') : null))
  const [tab, setTab] = useState<Tab>('Summary')
  const [cartCount, setCartCount] = useState(0)

  const refreshCartCount = useCallback(() => {
    api
      .cart()
      .then((c) => setCartCount(c.lines.reduce((n, l) => n + l.quantity, 0)))
      .catch(() => undefined)
  }, [])

  useEffect(() => {
    if (role === 'Customer') refreshCartCount()
  }, [role, refreshCartCount])

  if (!role) {
    return (
      <div className="layout">
        <main className="centered">
          <LoginForm
            onLoggedIn={() => {
              const r = tokenStore.getRole() ?? 'Admin'
              setRole(r)
              setTab(r === 'Admin' ? 'Summary' : 'Shop')
            }}
          />
        </main>
        <ToastHost />
      </div>
    )
  }

  const isAdmin = role === 'Admin'
  const tabs = isAdmin ? adminTabs : shopTabs
  const current: Tab = (tabs as readonly string[]).includes(tab) ? tab : tabs[0]

  return (
    <div className="layout">
      <header>
        <strong className="brand">{isAdmin ? 'E-Commerce admin' : 'E-Commerce store'}</strong>
        <nav aria-label="Main">
          {tabs.map((t) => (
            <button key={t} className={t === current ? 'tab active' : 'tab'} onClick={() => setTab(t)}>
              {t === 'Cart' && cartCount > 0 ? `Cart (${cartCount})` : t}
            </button>
          ))}
        </nav>
        <button
          className="secondary"
          onClick={() => {
            api.logout()
            setRole(null)
          }}
        >
          Sign out
        </button>
      </header>
      <main>
        <h1>{current}</h1>
        {current === 'Summary' && <SummaryPage />}
        {current === 'Products' && <ProductsPage />}
        {current === 'Orders' && <OrdersPage />}
        {current === 'Shop' && <ShopPage onCartChanged={refreshCartCount} />}
        {current === 'Wishlist' && <WishlistPage onCartChanged={refreshCartCount} />}
        {current === 'Cart' && <CartPage onChanged={refreshCartCount} onOrdered={() => setTab('My orders')} />}
        {current === 'My orders' && <MyOrdersPage />}
        {current === 'Addresses' && <AddressesPage />}
        {current === 'Inbox' && <NotificationsPage />}
      </main>
      <ToastHost />
    </div>
  )
}
