import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { api, money, type Cart, type Order, type Product } from './api'

function useMessage() {
  const [message, setMessage] = useState<string | null>(null)
  return [message, setMessage] as const
}

export function ShopPage({ onCartChanged }: { onCartChanged: () => void }) {
  const [products, setProducts] = useState<Product[] | null>(null)
  const [search, setSearch] = useState('')
  const [error, setError] = useMessage()
  const [notice, setNotice] = useMessage()

  const load = useCallback((term: string) => {
    api.shop(term).then((p) => setProducts(p.items)).catch((e: Error) => setError(e.message))
  }, [setError])

  useEffect(() => load(''), [load])

  async function add(p: Product) {
    setError(null)
    setNotice(null)
    try {
      await api.addToCart(p.id)
      setNotice(`${p.name} added to your cart.`)
      onCartChanged()
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not add to cart')
    }
  }

  return (
    <div>
      <form className="toolbar" onSubmit={(e: FormEvent) => { e.preventDefault(); load(search) }}>
        <input aria-label="Search products" placeholder="Search products" value={search} onChange={(e) => setSearch(e.target.value)} />
        <button type="submit" className="secondary">Search</button>
      </form>
      {error && <p role="alert" className="error">{error}</p>}
      {notice && <p role="status" className="notice">{notice}</p>}
      {!products ? <p>Loading...</p> : products.length === 0 ? <p>No products found.</p> : (
        <div className="grid">
          {products.map((p) => (
            <div className="card product" key={p.id}>
              <div className="muted">{p.category}</div>
              <h3>{p.name}</h3>
              <p className="muted">{p.description}</p>
              <div className="row">
                <strong>{money(p.price)}</strong>
                <button disabled={p.stock === 0} onClick={() => add(p)} aria-label={`Add ${p.name} to cart`}>
                  {p.stock === 0 ? 'Sold out' : 'Add to cart'}
                </button>
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  )
}

export function CartPage({ onChanged, onOrdered }: { onChanged: () => void; onOrdered: () => void }) {
  const [cart, setCart] = useState<Cart | null>(null)
  const [address, setAddress] = useState('')
  const [error, setError] = useMessage()
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    api.cart().then(setCart).catch((e: Error) => setError(e.message))
  }, [setError])

  async function run(action: () => Promise<Cart>) {
    setError(null)
    try {
      setCart(await action())
      onChanged()
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not update the cart')
    }
  }

  async function checkout(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await api.checkout(address)
      onChanged()
      onOrdered()
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Checkout failed')
    } finally {
      setBusy(false)
    }
  }

  if (!cart) return error ? <p role="alert" className="error">{error}</p> : <p>Loading...</p>

  return (
    <div>
      {error && <p role="alert" className="error">{error}</p>}
      {cart.lines.length === 0 ? <p>Your cart is empty.</p> : (
        <>
          <table className="card">
            <thead><tr><th>Item</th><th>Price</th><th>Qty</th><th>Total</th><th></th></tr></thead>
            <tbody>
              {cart.lines.map((l) => (
                <tr key={l.productId}>
                  <td>{l.name}</td>
                  <td>{money(l.unitPrice)}</td>
                  <td>
                    <input
                      className="qty"
                      type="number"
                      min={1}
                      aria-label={`Quantity of ${l.name}`}
                      value={l.quantity}
                      onChange={(e) => { const q = Number(e.target.value); if (q >= 1) run(() => api.setCartQuantity(l.productId, q)) }}
                    />
                  </td>
                  <td>{money(l.lineTotal)}</td>
                  <td><button className="secondary" onClick={() => run(() => api.removeFromCart(l.productId))}>Remove</button></td>
                </tr>
              ))}
            </tbody>
          </table>
          <form className="card" onSubmit={checkout}>
            <p><strong>Total: {money(cart.total)}</strong></p>
            <label>
              Shipping address
              <input value={address} onChange={(e) => setAddress(e.target.value)} required />
            </label>
            <button type="submit" disabled={busy}>{busy ? 'Placing order...' : 'Place order'}</button>
          </form>
        </>
      )}
    </div>
  )
}

export function MyOrdersPage() {
  const [orders, setOrders] = useState<Order[] | null>(null)
  const [error, setError] = useMessage()

  useEffect(() => {
    api.myOrders().then(setOrders).catch((e: Error) => setError(e.message))
  }, [setError])

  async function pay(order: Order, token: string) {
    setError(null)
    try {
      const updated = await api.pay(order.id, token)
      setOrders((cur) => cur?.map((o) => (o.id === updated.id ? updated : o)) ?? null)
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Payment failed')
    }
  }

  if (!orders) return error ? <p role="alert" className="error">{error}</p> : <p>Loading...</p>

  return (
    <div>
      {error && <p role="alert" className="error">{error}</p>}
      <p className="notice">Payments here are simulated. No real money or card is involved.</p>
      {orders.length === 0 ? <p>You have no orders yet.</p> : (
        <table className="card">
          <thead><tr><th>#</th><th>Date</th><th>Items</th><th>Total</th><th>Status</th><th>Payment</th></tr></thead>
          <tbody>
            {orders.map((o) => (
              <tr key={o.id}>
                <td>{o.id}</td>
                <td>{new Date(o.createdAtUtc).toLocaleString()}</td>
                <td>{o.items.map((i) => `${i.quantity} x ${i.productName}`).join(', ')}</td>
                <td>{money(o.total)}</td>
                <td>{o.status}</td>
                <td>
                  {o.status === 'Pending' ? (
                    <span className="row">
                      <button onClick={() => pay(o, 'tok_demo')}>Pay (simulated)</button>
                      <button className="secondary" onClick={() => pay(o, 'tok_decline')}>Try declined card</button>
                    </span>
                  ) : (o.paymentReference ?? '')}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  )
}
