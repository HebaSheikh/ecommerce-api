import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { api, money, type Address, type AppNotification, type Product } from './api'
import { errorText, parseUtc, toast } from './toasts'
import { EmptyState, SkeletonCards } from './ui'

export function WishlistPage({ onCartChanged }: { onCartChanged: () => void }) {
  const [items, setItems] = useState<Product[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  const load = useCallback(() => {
    api.wishlist().then(setItems).catch((e: Error) => setError(e.message))
  }, [])

  useEffect(load, [load])

  async function remove(p: Product) {
    try {
      await api.wishlistRemove(p.id)
      toast(`${p.name} removed from your wishlist.`)
      load()
    } catch (err) {
      toast(errorText(err, 'Could not update the wishlist'), 'error')
    }
  }

  async function add(p: Product) {
    try {
      await api.addToCart(p.id)
      toast(`${p.name} added to your cart.`)
      onCartChanged()
    } catch (err) {
      toast(errorText(err, 'Could not add to cart'), 'error')
    }
  }

  if (error) {
    return (
      <p role="alert" className="error">
        {error}
      </p>
    )
  }
  if (!items) return <SkeletonCards count={3} />
  if (items.length === 0) {
    return <EmptyState title="Your wishlist is empty" hint="Tap the heart on a product to save it here." />
  }

  return (
    <div className="grid">
      {items.map((p) => (
        <div className="card product" key={p.id}>
          <div className="product-img-wrap">
            <img
              className="product-img"
              src={api.productImageUrl(p.id)}
              alt={`Generated illustration of ${p.name}`}
              loading="lazy"
            />
          </div>
          <div className="muted">{p.category}</div>
          <h3>{p.name}</h3>
          <div className="row">
            <strong>{money(p.price)}</strong>
            <span className="row-inline">
              <button disabled={p.stock === 0} onClick={() => add(p)} aria-label={`Add ${p.name} to cart`}>
                {p.stock === 0 ? 'Sold out' : 'Add to cart'}
              </button>
              <button className="secondary" onClick={() => remove(p)} aria-label={`Remove ${p.name} from wishlist`}>
                Remove
              </button>
            </span>
          </div>
        </div>
      ))}
    </div>
  )
}

const emptyForm = { label: '', line1: '', city: '', country: '', isDefault: false }

export function AddressesPage() {
  const [items, setItems] = useState<Address[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [form, setForm] = useState(emptyForm)
  const [editing, setEditing] = useState<Address | null>(null)
  const [busy, setBusy] = useState(false)

  const load = useCallback(() => {
    api.addresses().then(setItems).catch((e: Error) => setError(e.message))
  }, [])

  useEffect(load, [load])

  function startEdit(a: Address) {
    setEditing(a)
    setForm({ label: a.label, line1: a.line1, city: a.city, country: a.country, isDefault: a.isDefault })
    setError(null)
  }

  async function submit(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      if (editing) {
        await api.updateAddress(editing.id, form)
        toast('Address updated.')
      } else {
        await api.createAddress(form)
        toast('Address saved.')
      }
      setForm(emptyForm)
      setEditing(null)
      load()
    } catch (err) {
      setError(errorText(err, 'Could not save the address'))
    } finally {
      setBusy(false)
    }
  }

  async function remove(a: Address) {
    setError(null)
    try {
      await api.deleteAddress(a.id)
      toast(`Address "${a.label}" deleted.`)
      load()
    } catch (err) {
      setError(errorText(err, 'Could not delete the address'))
    }
  }

  return (
    <div className="stack">
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {!items ? (
        <p role="status">Loading your addresses...</p>
      ) : items.length === 0 ? (
        <EmptyState title="No saved addresses" hint="Save an address to check out faster." />
      ) : (
        <div className="grid">
          {items.map((a) => (
            <div className="card" key={a.id}>
              <h3>
                {a.label} {a.isDefault && <span className="badge">Default</span>}
              </h3>
              <p className="muted">
                {a.line1}
                <br />
                {a.city}, {a.country}
              </p>
              <span className="row-inline">
                <button className="secondary" onClick={() => startEdit(a)}>
                  Edit
                </button>
                <button className="secondary" onClick={() => remove(a)} aria-label={`Delete address ${a.label}`}>
                  Delete
                </button>
              </span>
            </div>
          ))}
        </div>
      )}
      <form className="card" onSubmit={submit}>
        <h3>{editing ? `Edit "${editing.label}"` : 'Add an address'}</h3>
        <label>
          Label
          <input
            value={form.label}
            onChange={(e) => setForm({ ...form, label: e.target.value })}
            required
            maxLength={50}
            placeholder="Home, Work..."
          />
        </label>
        <label>
          Street address
          <input value={form.line1} onChange={(e) => setForm({ ...form, line1: e.target.value })} required maxLength={200} />
        </label>
        <label>
          City
          <input value={form.city} onChange={(e) => setForm({ ...form, city: e.target.value })} required maxLength={100} />
        </label>
        <label>
          Country
          <input value={form.country} onChange={(e) => setForm({ ...form, country: e.target.value })} required maxLength={100} />
        </label>
        <label className="row-inline">
          <input
            type="checkbox"
            checked={form.isDefault}
            onChange={(e) => setForm({ ...form, isDefault: e.target.checked })}
          />
          Make this my default address
        </label>
        <span className="row-inline">
          <button type="submit" disabled={busy}>
            {busy ? 'Saving...' : editing ? 'Update address' : 'Save address'}
          </button>
          {editing && (
            <button
              type="button"
              className="secondary"
              onClick={() => {
                setEditing(null)
                setForm(emptyForm)
              }}
            >
              Cancel
            </button>
          )}
        </span>
      </form>
    </div>
  )
}

export function NotificationsPage() {
  const [items, setItems] = useState<AppNotification[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    api.notifications().then(setItems).catch((e: Error) => setError(e.message))
  }, [])

  if (error) {
    return (
      <p role="alert" className="error">
        {error}
      </p>
    )
  }

  return (
    <div className="stack">
      <p className="notice">These are simulated email notifications. No real email is ever sent.</p>
      {!items ? (
        <p role="status">Loading notifications...</p>
      ) : items.length === 0 ? (
        <EmptyState title="No notifications yet" hint="Registering and placing orders creates simulated emails here." />
      ) : (
        <ul className="notifications">
          {items.map((n) => (
            <li key={n.id} className="card notification">
              <div className="row">
                <strong>{n.subject}</strong>
                <span className="muted">{parseUtc(n.createdAtUtc).toLocaleString()}</span>
              </div>
              <p>{n.body}</p>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
