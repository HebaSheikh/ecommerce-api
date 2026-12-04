import { useCallback, useEffect, useState } from 'react'
import { api, tokenStore } from './api'
import { LoginForm } from './LoginForm'
import { OrdersPage } from './OrdersPage'
import { ProductsPage } from './ProductsPage'
import { AddressesPage, NotificationsPage, WishlistPage } from './AccountPages'
import { ShopPage } from './Catalog'
import { HomePage, type ShopPreset } from './Home'
import { ProductPage } from './ProductPage'
import { CartPage, MyOrdersPage } from './Storefront'
import { SummaryPage } from './SummaryPage'
import { ToastHost } from './ui'

const adminTabs = ['Summary', 'Products', 'Orders'] as const
const shopTabs = ['Home', 'Shop', 'Wishlist', 'Cart', 'My orders', 'Addresses', 'Inbox'] as const
type Tab = (typeof adminTabs)[number] | (typeof shopTabs)[number]

const THEME_KEY = 'ecommerce.theme'

function useTheme() {
  const [theme, setTheme] = useState<'light' | 'dark'>(() => {
    const saved = localStorage.getItem(THEME_KEY)
    if (saved === 'dark' || saved === 'light') return saved
    return window.matchMedia?.('(prefers-color-scheme: dark)').matches ? 'dark' : 'light'
  })
  useEffect(() => {
    document.documentElement.dataset.theme = theme
    localStorage.setItem(THEME_KEY, theme)
  }, [theme])
  return [theme, () => setTheme((t) => (t === 'dark' ? 'light' : 'dark'))] as const
}

export default function App() {
  const [theme, toggleTheme] = useTheme()
  const [productId, setProductId] = useState<number | null>(null)
  const [preset, setPreset] = useState<ShopPreset | undefined>(undefined)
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
              setTab(r === 'Admin' ? 'Summary' : 'Home')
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
            <button key={t} className={t === current ? 'tab active' : 'tab'} onClick={() => { setProductId(null); setTab(t) }}>
              {t === 'Cart' && cartCount > 0 ? `Cart (${cartCount})` : t}
            </button>
          ))}
        </nav>
        <button className="secondary" onClick={toggleTheme} aria-pressed={theme === 'dark'}>
          {theme === 'dark' ? 'Light mode' : 'Dark mode'}
        </button>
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
        <h1>{productId !== null ? 'Product details' : current}</h1>
        {current === 'Summary' && <SummaryPage />}
        {current === 'Products' && <ProductsPage />}
        {current === 'Orders' && <OrdersPage />}
        {productId !== null && current !== 'Cart' ? (
          <ProductPage id={productId} onBack={() => setProductId(null)} onOpen={setProductId} onCartChanged={refreshCartCount} />
        ) : (
          <>
            {current === 'Home' && (
              <HomePage
                onOpen={setProductId}
                onCartChanged={refreshCartCount}
                onShop={(p) => {
                  setPreset({ ...p, key: Date.now() })
                  setTab('Shop')
                }}
              />
            )}
            {current === 'Shop' && <ShopPage key={preset?.key ?? 0} preset={preset} onOpen={setProductId} onCartChanged={refreshCartCount} />}
          </>
        )}
        {current === 'Wishlist' && productId === null && <WishlistPage onCartChanged={refreshCartCount} />}
        {current === 'Cart' && <CartPage onChanged={refreshCartCount} onOrdered={() => setTab('My orders')} />}
        {current === 'My orders' && <MyOrdersPage />}
        {current === 'Addresses' && <AddressesPage />}
        {current === 'Inbox' && <NotificationsPage />}
      </main>
      <ToastHost />
    </div>
  )
}
