import { useCallback, useEffect, useState, type FormEvent } from 'react'
import {
  api,
  money,
  type Address,
  type Cart,
  type Order,
  type Product,
  type ReviewList,
} from './api'
import { errorText, parseUtc, toast } from './toasts'
import { EmptyState, HoldCountdown, SkeletonCards, Stars } from './ui'

function ProductImage({ product, size }: { product: Product; size: 'card' | 'hero' }) {
  return (
    <img
      className={size === 'card' ? 'product-img' : 'product-hero'}
      src={api.productImageUrl(product.id)}
      alt={`Generated illustration of ${product.name}`}
      loading="lazy"
    />
  )
}

function Heart({ active, onToggle, name }: { active: boolean; onToggle: () => void; name: string }) {
  return (
    <button
      type="button"
      className={active ? 'heart active' : 'heart'}
      aria-pressed={active}
      aria-label={active ? `Remove ${name} from wishlist` : `Add ${name} to wishlist`}
      title={active ? 'Remove from wishlist' : 'Add to wishlist'}
      onClick={(e) => {
        e.stopPropagation()
        onToggle()
      }}
    >
      {active ? '♥' : '♡'}
    </button>
  )
}

export function ShopPage({ onCartChanged }: { onCartChanged: () => void }) {
  const [products, setProducts] = useState<Product[] | null>(null)
  const [wishlist, setWishlist] = useState<Set<number>>(new Set())
  const [search, setSearch] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [selected, setSelected] = useState<Product | null>(null)

  const load = useCallback((term: string) => {
    api
      .shop(term)
      .then((p) => {
        setError(null)
        setProducts(p.items)
      })
      .catch((e: Error) => setError(e.message))
  }, [])

  useEffect(() => {
    load('')
    api
      .wishlist()
      .then((items) => setWishlist(new Set(items.map((p) => p.id))))
      .catch(() => undefined)
  }, [load])

  async function toggleWishlist(p: Product) {
    const next = new Set(wishlist)
    try {
      if (next.has(p.id)) {
        await api.wishlistRemove(p.id)
        next.delete(p.id)
        toast(`${p.name} removed from your wishlist.`)
      } else {
        await api.wishlistAdd(p.id)
        next.add(p.id)
        toast(`${p.name} saved to your wishlist.`)
      }
      setWishlist(next)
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

  return (
    <div>
      <form
        className="toolbar"
        role="search"
        onSubmit={(e: FormEvent) => {
          e.preventDefault()
          load(search)
        }}
      >
        <input
          aria-label="Search products"
          placeholder="Search products"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
        <button type="submit" className="secondary">
          Search
        </button>
      </form>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {!products ? (
        <SkeletonCards />
      ) : products.length === 0 ? (
        <EmptyState title="No products found" hint="Try a different search term." />
      ) : (
        <div className="grid">
          {products.map((p) => (
            <div
              className="card product"
              key={p.id}
              role="button"
              tabIndex={0}
              aria-label={`View details of ${p.name}`}
              onClick={() => setSelected(p)}
              onKeyDown={(e) => {
                if (e.key === 'Enter' || e.key === ' ') {
                  e.preventDefault()
                  setSelected(p)
                }
              }}
            >
              <div className="product-img-wrap">
                <ProductImage product={p} size="card" />
                <Heart active={wishlist.has(p.id)} name={p.name} onToggle={() => toggleWishlist(p)} />
              </div>
              <div className="muted">{p.category}</div>
              <h3>{p.name}</h3>
              <p className="muted clamp">{p.description}</p>
              <div className="row">
                <strong>{money(p.price)}</strong>
                <button
                  disabled={p.stock === 0}
                  onClick={(e) => {
                    e.stopPropagation()
                    void add(p)
                  }}
                  aria-label={`Add ${p.name} to cart`}
                >
                  {p.stock === 0 ? 'Sold out' : 'Add to cart'}
                </button>
              </div>
              {p.stock > 0 && p.stock <= 5 && <p className="low-stock">Only {p.stock} left</p>}
            </div>
          ))}
        </div>
      )}
      {selected && (
        <ProductDetail
          product={selected}
          wishlisted={wishlist.has(selected.id)}
          onToggleWishlist={() => toggleWishlist(selected)}
          onAddToCart={() => add(selected)}
          onClose={() => setSelected(null)}
        />
      )}
    </div>
  )
}

function ProductDetail({
  product,
  wishlisted,
  onToggleWishlist,
  onAddToCart,
  onClose,
}: {
  product: Product
  wishlisted: boolean
  onToggleWishlist: () => void
  onAddToCart: () => void
  onClose: () => void
}) {
  const [list, setList] = useState<ReviewList | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [rating, setRating] = useState(5)
  const [comment, setComment] = useState('')
  const [busy, setBusy] = useState(false)

  const load = useCallback(() => {
    api
      .reviews(product.id)
      .then(setList)
      .catch((e: Error) => setError(e.message))
  }, [product.id])

  useEffect(load, [load])

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose()
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [onClose])

  async function submitReview(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await api.putReview(product.id, rating, comment)
      setComment('')
      setRating(5)
      toast('Your review was saved.')
      load()
    } catch (err) {
      setError(errorText(err, 'Could not save your review'))
    } finally {
      setBusy(false)
    }
  }

  async function removeReview() {
    setError(null)
    try {
      await api.deleteReview(product.id)
      toast('Your review was deleted.')
      load()
    } catch (err) {
      setError(errorText(err, 'Could not delete your review'))
    }
  }

  const mine = list?.reviews.find((r) => r.mine)

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div
        className="modal card"
        role="dialog"
        aria-modal="true"
        aria-label={product.name}
        onClick={(e) => e.stopPropagation()}
      >
        <div className="modal-head">
          <ProductImage product={product} size="hero" />
          <div>
            <div className="muted">{product.category}</div>
            <h2>{product.name}</h2>
            {list && list.count > 0 ? (
              <p className="row-inline">
                <Stars value={list.averageRating} />
                <span className="muted">
                  {list.averageRating.toFixed(1)} ({list.count} review{list.count === 1 ? '' : 's'})
                </span>
              </p>
            ) : (
              <p className="muted">No reviews yet.</p>
            )}
            <p>{product.description}</p>
            <p className="row">
              <strong className="price">{money(product.price)}</strong>
              <span className="row-inline">
                <Heart active={wishlisted} name={product.name} onToggle={onToggleWishlist} />
                <button disabled={product.stock === 0} onClick={onAddToCart}>
                  {product.stock === 0 ? 'Sold out' : 'Add to cart'}
                </button>
              </span>
            </p>
          </div>
          <button type="button" className="secondary close" aria-label="Close details" onClick={onClose}>
            ×
          </button>
        </div>

        <h3>Reviews</h3>
        {error && (
          <p role="alert" className="error">
            {error}
          </p>
        )}
        {!list ? (
          <p>Loading reviews...</p>
        ) : list.reviews.length === 0 ? (
          <p className="muted">Be the first to review this product.</p>
        ) : (
          <ul className="reviews">
            {list.reviews.map((r) => (
              <li key={r.id} className="review">
                <div className="row-inline">
                  <strong>{r.authorName}</strong>
                  <Stars value={r.rating} />
                  {r.verifiedPurchase && <span className="badge">Verified purchase</span>}
                </div>
                <p>{r.comment}</p>
                <span className="muted">{parseUtc(r.createdAtUtc).toLocaleDateString()}</span>
                {r.mine && (
                  <button type="button" className="secondary" onClick={removeReview}>
                    Delete my review
                  </button>
                )}
              </li>
            ))}
          </ul>
        )}

        <form onSubmit={submitReview} className="review-form">
          <h3>{mine ? 'Update your review' : 'Write a review'}</h3>
          <label>
            Rating
            <select value={rating} onChange={(e) => setRating(Number(e.target.value))} aria-label="Rating">
              {[5, 4, 3, 2, 1].map((n) => (
                <option key={n} value={n}>
                  {n} star{n === 1 ? '' : 's'}
                </option>
              ))}
            </select>
          </label>
          <label>
            Comment
            <textarea
              value={comment}
              onChange={(e) => setComment(e.target.value)}
              required
              maxLength={1000}
              rows={3}
              aria-label="Review comment"
            />
          </label>
          <button type="submit" disabled={busy}>
            {busy ? 'Saving...' : mine ? 'Update review' : 'Submit review'}
          </button>
        </form>
      </div>
    </div>
  )
}

export function CartPage({ onChanged, onOrdered }: { onChanged: () => void; onOrdered: () => void }) {
  const [cart, setCart] = useState<Cart | null>(null)
  const [addresses, setAddresses] = useState<Address[]>([])
  const [addressMode, setAddressMode] = useState<'saved' | 'custom'>('custom')
  const [addressId, setAddressId] = useState<number | null>(null)
  const [address, setAddress] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    api.cart().then(setCart).catch((e: Error) => setError(e.message))
    api
      .addresses()
      .then((list) => {
        setAddresses(list)
        const def = list.find((a) => a.isDefault) ?? list[0]
        if (def) {
          setAddressMode('saved')
          setAddressId(def.id)
        }
      })
      .catch(() => undefined)
  }, [])

  async function run(action: () => Promise<Cart>) {
    setError(null)
    try {
      setCart(await action())
      onChanged()
    } catch (err) {
      setError(errorText(err, 'Could not update the cart'))
    }
  }

  async function checkout(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await api.checkout(addressMode === 'saved' ? undefined : address, addressMode === 'saved' ? (addressId ?? undefined) : undefined)
      toast('Order placed.')
      onChanged()
      onOrdered()
    } catch (err) {
      setError(errorText(err, 'Checkout failed'))
    } finally {
      setBusy(false)
    }
  }

  if (!cart) {
    return error ? (
      <p role="alert" className="error">
        {error}
      </p>
    ) : (
      <p role="status">Loading your cart...</p>
    )
  }

  if (cart.lines.length === 0) {
    return <EmptyState title="Your cart is empty" hint="Browse the shop and add something you like." />
  }

  return (
    <div>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {cart.reservedUntilUtc && <HoldCountdown until={cart.reservedUntilUtc} />}
      <table className="card">
        <thead>
          <tr>
            <th scope="col">Item</th>
            <th scope="col">Price</th>
            <th scope="col">Qty</th>
            <th scope="col">Total</th>
            <th scope="col">
              <span className="sr-only">Actions</span>
            </th>
          </tr>
        </thead>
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
                  onChange={(e) => {
                    const q = Number(e.target.value)
                    if (q >= 1) void run(() => api.setCartQuantity(l.productId, q))
                  }}
                />
              </td>
              <td>{money(l.lineTotal)}</td>
              <td>
                <button className="secondary" onClick={() => run(() => api.removeFromCart(l.productId))}>
                  Remove
                </button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      <form className="card checkout" onSubmit={checkout}>
        <p>
          <strong>Total: {money(cart.total)}</strong>
        </p>
        {addresses.length > 0 && (
          <fieldset>
            <legend>Shipping address</legend>
            <label className="row-inline">
              <input
                type="radio"
                name="addressMode"
                checked={addressMode === 'saved'}
                onChange={() => setAddressMode('saved')}
              />
              Use a saved address
            </label>
            {addressMode === 'saved' && (
              <label>
                Saved address
                <select
                  value={addressId ?? ''}
                  onChange={(e) => setAddressId(Number(e.target.value))}
                  aria-label="Saved address"
                >
                  {addresses.map((a) => (
                    <option key={a.id} value={a.id}>
                      {a.label} - {a.line1}, {a.city}, {a.country}
                      {a.isDefault ? ' (default)' : ''}
                    </option>
                  ))}
                </select>
              </label>
            )}
            <label className="row-inline">
              <input
                type="radio"
                name="addressMode"
                checked={addressMode === 'custom'}
                onChange={() => setAddressMode('custom')}
              />
              Enter a new address
            </label>
          </fieldset>
        )}
        {addressMode === 'custom' && (
          <label>
            Shipping address
            <input value={address} onChange={(e) => setAddress(e.target.value)} required />
          </label>
        )}
        <button type="submit" disabled={busy}>
          {busy ? 'Placing order...' : 'Place order'}
        </button>
      </form>
    </div>
  )
}

export function MyOrdersPage() {
  const [orders, setOrders] = useState<Order[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    api.myOrders().then(setOrders).catch((e: Error) => setError(e.message))
  }, [])

  async function pay(order: Order, token: string) {
    setError(null)
    try {
      const updated = await api.pay(order.id, token)
      setOrders((cur) => cur?.map((o) => (o.id === updated.id ? updated : o)) ?? null)
      toast(updated.status === 'Paid' ? `Order ${order.id} paid (simulated).` : `Payment for order ${order.id} was declined.`)
    } catch (err) {
      setError(errorText(err, 'Payment failed'))
    }
  }

  if (!orders) {
    return error ? (
      <p role="alert" className="error">
        {error}
      </p>
    ) : (
      <p role="status">Loading your orders...</p>
    )
  }

  return (
    <div>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      <p className="notice">Payments here are simulated. No real money or card is involved.</p>
      {orders.length === 0 ? (
        <EmptyState title="You have no orders yet" hint="Place an order from your cart to see it here." />
      ) : (
        <table className="card">
          <thead>
            <tr>
              <th scope="col">#</th>
              <th scope="col">Date</th>
              <th scope="col">Items</th>
              <th scope="col">Total</th>
              <th scope="col">Status</th>
              <th scope="col">Payment</th>
            </tr>
          </thead>
          <tbody>
            {orders.map((o) => (
              <tr key={o.id}>
                <td>{o.id}</td>
                <td>{parseUtc(o.createdAtUtc).toLocaleString()}</td>
                <td>{o.items.map((i) => `${i.quantity} x ${i.productName}`).join(', ')}</td>
                <td>{money(o.total)}</td>
                <td>
                  <span className={`status status-${o.status.toLowerCase()}`}>{o.status}</span>
                </td>
                <td>
                  {o.status === 'Pending' ? (
                    <span className="row-inline">
                      <button onClick={() => pay(o, 'tok_demo')}>Pay (simulated)</button>
                      <button className="secondary" onClick={() => pay(o, 'tok_decline')}>
                        Try declined card
                      </button>
                    </span>
                  ) : (
                    (o.paymentReference ?? '')
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  )
}
