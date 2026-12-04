import { useEffect, useState, type FormEvent } from 'react'
import { api, money, type Address, type Cart, type Order } from './api'
import { errorText, parseUtc, toast } from './toasts'
import { EmptyState, HoldCountdown } from './ui'

export function OrderTimeline({ order }: { order: Order }) {
  const steps = order.timeline ?? []
  if (steps.length === 0) return null
  return (
    <ol className="timeline" aria-label={`Tracking for order ${order.id}`}>
      {steps.map((s) => (
        <li key={s.step} className={s.reached ? (s.step === 'Cancelled' ? 'done cancelled' : 'done') : ''} aria-current={s.reached ? undefined : undefined}>
          <span className="dot-mark" aria-hidden="true">{s.reached ? '✓' : ''}</span>
          <span className="step-name">{s.step}</span>
          <span className="muted">{s.atUtc ? parseUtc(s.atUtc).toLocaleDateString() : s.reached ? 'Done' : 'Waiting'}</span>
        </li>
      ))}
    </ol>
  )
}

function Stepper({ step }: { step: number }) {
  const names = ['Cart', 'Delivery', 'Review and pay']
  return (
    <ol className="stepper" aria-label="Checkout steps">
      {names.map((n, i) => (
        <li key={n} className={i + 1 === step ? 'current' : i + 1 < step ? 'done' : ''} aria-current={i + 1 === step ? 'step' : undefined}>
          <span className="step-num">{i + 1}</span> {n}
        </li>
      ))}
    </ol>
  )
}

type PayChoice = 'now' | 'decline' | 'later'

export function CartPage({ onChanged, onOrdered }: { onChanged: () => void; onOrdered: () => void }) {
  const [cart, setCart] = useState<Cart | null>(null)
  const [step, setStep] = useState(1)
  const [addresses, setAddresses] = useState<Address[]>([])
  const [addressMode, setAddressMode] = useState<'saved' | 'custom'>('custom')
  const [addressId, setAddressId] = useState<number | null>(null)
  const [address, setAddress] = useState('')
  const [coupon, setCoupon] = useState('')
  const [appliedCoupon, setAppliedCoupon] = useState<string | null>(null)
  const [payChoice, setPayChoice] = useState<PayChoice>('now')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [placed, setPlaced] = useState<{ order: Order; note: string } | null>(null)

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

  /** Reload the cart priced with the applied coupon (if any). */
  async function reprice(code: string | null, base?: Cart) {
    const next = code ? await api.quote(code) : (base ?? (await api.cart()))
    setCart(next)
    return next
  }

  async function run(action: () => Promise<Cart>) {
    setError(null)
    try {
      const updated = await action()
      setCart(updated)
      if (appliedCoupon) {
        try {
          await reprice(appliedCoupon)
        } catch (err) {
          setAppliedCoupon(null)
          setCart(updated)
          toast(errorText(err, 'The coupon no longer applies'), 'error')
        }
      }
      onChanged()
    } catch (err) {
      setError(errorText(err, 'Could not update the cart'))
    }
  }

  async function applyCoupon(e: FormEvent) {
    e.preventDefault()
    if (!coupon.trim()) return
    setError(null)
    try {
      const quoted = await api.quote(coupon.trim())
      setCart(quoted)
      setAppliedCoupon(quoted.couponCode ?? coupon.trim().toUpperCase())
      setCoupon('')
      toast(`Coupon ${quoted.couponCode} applied.`)
    } catch (err) {
      setError(errorText(err, 'Could not apply that coupon'))
    }
  }

  async function removeCoupon() {
    setAppliedCoupon(null)
    setError(null)
    try {
      await reprice(null)
    } catch (err) {
      setError(errorText(err, 'Could not update the cart'))
    }
  }

  const deliveryOk = addressMode === 'saved' ? addressId !== null : address.trim().length > 0
  const chosenAddress =
    addressMode === 'saved'
      ? (() => {
          const a = addresses.find((x) => x.id === addressId)
          return a ? `${a.line1}, ${a.city}, ${a.country}` : ''
        })()
      : address.trim()

  async function placeOrder() {
    setBusy(true)
    setError(null)
    try {
      let order = await api.checkout(
        addressMode === 'saved' ? undefined : address,
        addressMode === 'saved' ? (addressId ?? undefined) : undefined,
        appliedCoupon ?? undefined,
      )
      let note = 'Your order is placed and waiting for payment. Pay from My orders.'
      if (payChoice !== 'later') {
        try {
          order = await api.pay(order.id, payChoice === 'decline' ? 'tok_decline' : 'tok_demo')
          note = 'Payment received (simulated). No real money moved.'
        } catch (err) {
          note = `${errorText(err, 'Payment failed')}. Your order is saved as pending, and you can retry from My orders.`
        }
      }
      onChanged()
      setPlaced({ order, note })
      toast('Order placed.')
    } catch (err) {
      setError(errorText(err, 'Checkout failed'))
    } finally {
      setBusy(false)
    }
  }

  if (placed) {
    return (
      <div className="card confirmation">
        <h2>Thank you, order #{placed.order.id} is placed</h2>
        <p>{placed.note}</p>
        <OrderTimeline order={placed.order} />
        <p><strong>Total: {money(placed.order.total)}</strong></p>
        <button type="button" onClick={onOrdered}>Track my orders</button>
      </div>
    )
  }

  if (!cart) {
    return error ? <p role="alert" className="error">{error}</p> : <p role="status">Loading your cart...</p>
  }

  if (cart.lines.length === 0) {
    return <EmptyState title="Your cart is empty" hint="Browse the shop and add something you like." />
  }

  const discount = cart.discount ?? 0
  const subtotal = cart.total + discount
  const summary = (
    <div className="card summary">
      <h2>Order summary</h2>
      <dl>
        <div><dt>Subtotal</dt><dd>{money(subtotal)}</dd></div>
        {discount > 0 && <div className="discount"><dt>Coupon {cart.couponCode}</dt><dd>-{money(discount)}</dd></div>}
        <div><dt>Shipping</dt><dd>Free</dd></div>
        <div className="total"><dt>Total</dt><dd>{money(cart.total)}</dd></div>
      </dl>
    </div>
  )

  return (
    <div>
      <Stepper step={step} />
      {error && <p role="alert" className="error">{error}</p>}
      {cart.reservedUntilUtc && <HoldCountdown until={cart.reservedUntilUtc} />}
      <div className="cart-layout">
        <div>
          {step === 1 && (
            <>
              <table className="card">
                <thead>
                  <tr>
                    <th scope="col">Item</th>
                    <th scope="col">Price</th>
                    <th scope="col">Qty</th>
                    <th scope="col">Total</th>
                    <th scope="col"><span className="sr-only">Actions</span></th>
                  </tr>
                </thead>
                <tbody>
                  {cart.lines.map((l) => (
                    <tr key={l.productId}>
                      <td className="cart-item">
                        <img className="cart-thumb" src={api.productImageUrl(l.productId)} alt="" />
                        <span>{l.name}</span>
                      </td>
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
                        <button className="secondary" onClick={() => run(() => api.removeFromCart(l.productId))}>Remove</button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
              <form className="card coupon" onSubmit={applyCoupon}>
                <label>
                  Coupon code
                  <span className="row-inline">
                    <input value={coupon} onChange={(e) => setCoupon(e.target.value)} placeholder="Try WELCOME10" aria-label="Coupon code" />
                    <button type="submit" className="secondary">Apply</button>
                  </span>
                </label>
                {appliedCoupon && (
                  <p className="chips">
                    <span className="chip applied">{appliedCoupon} applied</span>
                    <button type="button" className="link" onClick={() => void removeCoupon()}>Remove coupon</button>
                  </p>
                )}
                <p className="muted">Demo codes: WELCOME10 (10% off), TECH15 (15% off $50+), SAVE20 ($20 off $100+).</p>
              </form>
            </>
          )}

          {step === 2 && (
            <form className="card checkout" onSubmit={(e) => { e.preventDefault(); if (deliveryOk) setStep(3) }}>
              <h2>Delivery address</h2>
              {addresses.length > 0 && (
                <fieldset>
                  <legend>Shipping address</legend>
                  <label className="row-inline">
                    <input type="radio" name="addressMode" checked={addressMode === 'saved'} onChange={() => setAddressMode('saved')} />
                    Use a saved address
                  </label>
                  {addressMode === 'saved' && (
                    <label>
                      Saved address
                      <select value={addressId ?? ''} onChange={(e) => setAddressId(Number(e.target.value))} aria-label="Saved address">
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
                    <input type="radio" name="addressMode" checked={addressMode === 'custom'} onChange={() => setAddressMode('custom')} />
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
              <div className="step-actions">
                <button type="button" className="secondary" onClick={() => setStep(1)}>Back</button>
                <button type="submit" disabled={!deliveryOk}>Continue to review</button>
              </div>
            </form>
          )}

          {step === 3 && (
            <div className="card checkout">
              <h2>Review and pay</h2>
              <p><strong>Deliver to:</strong> {chosenAddress}</p>
              <ul className="review-lines">
                {cart.lines.map((l) => (
                  <li key={l.productId}>{l.quantity} x {l.name} <span className="muted">{money(l.lineTotal)}</span></li>
                ))}
              </ul>
              <fieldset>
                <legend>Payment (simulated)</legend>
                <label className="row-inline"><input type="radio" name="pay" checked={payChoice === 'now'} onChange={() => setPayChoice('now')} /> Pay now with the demo card</label>
                <label className="row-inline"><input type="radio" name="pay" checked={payChoice === 'decline'} onChange={() => setPayChoice('decline')} /> Pay now with a declined test card</label>
                <label className="row-inline"><input type="radio" name="pay" checked={payChoice === 'later'} onChange={() => setPayChoice('later')} /> Pay later from My orders</label>
              </fieldset>
              <p className="muted">No real money or card is involved.</p>
              <div className="step-actions">
                <button type="button" className="secondary" onClick={() => setStep(2)}>Back</button>
                <button type="button" disabled={busy} onClick={() => void placeOrder()}>{busy ? 'Placing order...' : 'Place order'}</button>
              </div>
            </div>
          )}
        </div>
        <div>
          {summary}
          {step === 1 && (
            <button type="button" className="wide" onClick={() => setStep(2)}>Continue to delivery</button>
          )}
        </div>
      </div>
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
    return error ? <p role="alert" className="error">{error}</p> : <p role="status">Loading your orders...</p>
  }

  return (
    <div className="stack">
      {error && <p role="alert" className="error">{error}</p>}
      <p className="notice">Payments here are simulated. No real money or card is involved.</p>
      {orders.length === 0 ? (
        <EmptyState title="You have no orders yet" hint="Place an order from your cart to see it here." />
      ) : (
        orders.map((o) => (
          <article className="card order-card" key={o.id} aria-label={`Order ${o.id}`}>
            <div className="row">
              <h2>Order #{o.id}</h2>
              <span className={`status status-${o.status.toLowerCase()}`}>{o.status}</span>
            </div>
            <p className="muted">Placed {parseUtc(o.createdAtUtc).toLocaleString()} · Ship to {o.shippingAddress}</p>
            <OrderTimeline order={o} />
            <ul className="order-items">
              {o.items.map((i) => (
                <li key={i.productId}>
                  <img className="cart-thumb" src={api.productImageUrl(i.productId)} alt="" />
                  <span>{i.quantity} x {i.productName}</span>
                  <span className="muted">{money(i.unitPrice * i.quantity)}</span>
                </li>
              ))}
            </ul>
            <div className="row">
              <span>
                {(o.discount ?? 0) > 0 && <span className="muted">Subtotal {money(o.subtotal ?? o.total)}, discount -{money(o.discount ?? 0)}. </span>}
                <strong>Total {money(o.total)}</strong>
              </span>
              {o.status === 'Pending' ? (
                <span className="row-inline">
                  <button onClick={() => pay(o, 'tok_demo')}>Pay (simulated)</button>
                  <button className="secondary" onClick={() => pay(o, 'tok_decline')}>Try declined card</button>
                </span>
              ) : (
                o.paymentReference && <span className="muted">Payment ref {o.paymentReference}</span>
              )}
            </div>
          </article>
        ))
      )}
    </div>
  )
}
