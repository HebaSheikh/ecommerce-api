/**
 * Demo mode: an in-browser stand-in for the REST API, used only by the GitHub Pages demo build
 * (VITE_DEMO=1). It answers the same /api/... routes as the real ASP.NET Core API, with demo data
 * kept in this browser's localStorage. Nothing here talks to a server, and no real payment happens.
 * Reset the demo by clearing site data, or with the "Reset demo data" link in the banner.
 */
import { photos } from './photos'

type Json = Record<string, unknown>
type User = { email: string; fullName: string; role: 'Admin' | 'Customer' }
type P = { id: number; name: string; description: string; category: string; price: number; stock: number }
type OrderItem = { productId: number; productName: string; unitPrice: number; quantity: number }
type Order = { id: number; owner: string; createdAtUtc: string; status: string; total: number; shippingAddress: string; items: OrderItem[]; paymentReference: string | null }
type Review = { id: number; productId: number; owner: string; authorName: string; rating: number; comment: string; createdAtUtc: string }
type Addr = { id: number; owner: string; label: string; line1: string; city: string; country: string; isDefault: boolean }
type Note = { id: number; owner: string; subject: string; body: string; createdAtUtc: string }
type State = {
  seq: number
  users: User[]
  products: P[]
  carts: Record<string, Record<number, number>>
  orders: Order[]
  reviews: Review[]
  wishlists: Record<string, number[]>
  addresses: Addr[]
  notes: Note[]
}

export const DEMO_ADMIN = 'admin@demo.example'
export const DEMO_CUSTOMER = 'customer@demo.example'
export const DEMO_PASSWORD = 'demo1234'
const KEY = 'ecommerce.demo.state.v1'
const now = () => new Date().toISOString()

function seed(): State {
  const day = 86400000
  const ago = (d: number) => new Date(Date.now() - d * day).toISOString()
  return {
    seq: 100,
    users: [
      { email: DEMO_ADMIN, fullName: 'Demo Admin', role: 'Admin' },
      { email: DEMO_CUSTOMER, fullName: 'Demo Customer', role: 'Customer' },
    ],
    products: [
      { id: 1, name: 'Wireless Mouse', description: '2.4 GHz optical mouse', category: 'Accessories', price: 19.99, stock: 50 },
      { id: 2, name: 'Mechanical Keyboard', description: 'Tenkeyless, brown switches', category: 'Accessories', price: 79.9, stock: 25 },
      { id: 3, name: '27-inch Monitor', description: '1440p IPS display', category: 'Displays', price: 249, stock: 10 },
      { id: 4, name: 'USB-C Hub', description: '7-in-1 hub with HDMI', category: 'Accessories', price: 34.5, stock: 4 },
    ],
    carts: {},
    orders: [
      { id: 1, owner: DEMO_CUSTOMER, createdAtUtc: ago(6), status: 'Delivered', total: 99.89, shippingAddress: '12 Nile Corniche, Cairo, Egypt', items: [{ productId: 2, productName: 'Mechanical Keyboard', unitPrice: 79.9, quantity: 1 }, { productId: 1, productName: 'Wireless Mouse', unitPrice: 19.99, quantity: 1 }], paymentReference: 'sim_demo0001' },
      { id: 2, owner: DEMO_CUSTOMER, createdAtUtc: ago(2), status: 'Shipped', total: 249, shippingAddress: '12 Nile Corniche, Cairo, Egypt', items: [{ productId: 3, productName: '27-inch Monitor', unitPrice: 249, quantity: 1 }], paymentReference: 'sim_demo0002' },
      { id: 3, owner: DEMO_CUSTOMER, createdAtUtc: ago(0.1), status: 'Pending', total: 34.5, shippingAddress: '12 Nile Corniche, Cairo, Egypt', items: [{ productId: 4, productName: 'USB-C Hub', unitPrice: 34.5, quantity: 1 }], paymentReference: null },
    ],
    reviews: [{ id: 1, productId: 2, owner: DEMO_CUSTOMER, authorName: 'Demo Customer', rating: 5, comment: 'Great typing feel for the price.', createdAtUtc: ago(4) }],
    wishlists: { [DEMO_CUSTOMER]: [3] },
    addresses: [{ id: 1, owner: DEMO_CUSTOMER, label: 'Home', line1: '12 Nile Corniche', city: 'Cairo', country: 'Egypt', isDefault: true }],
    notes: [{ id: 1, owner: DEMO_CUSTOMER, subject: 'Welcome to the demo store', body: 'This is a simulated notification. No email is sent from the demo.', createdAtUtc: ago(6) }],
  }
}

let state: State = load()
function load(): State {
  try {
    const raw = localStorage.getItem(KEY)
    if (raw) return JSON.parse(raw) as State
  } catch {
    /* fall through to fresh data */
  }
  return seed()
}
function save() {
  try {
    localStorage.setItem(KEY, JSON.stringify(state))
  } catch {
    /* storage may be unavailable; the demo still works in memory */
  }
}
export function resetDemo() {
  state = seed()
  save()
}

class HttpError extends Error {
  status: number
  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}
const nextId = () => ++state.seq

function who(token: string | null): User {
  const u = token?.startsWith('demo.') ? state.users.find((x) => x.email === token.slice(5)) : undefined
  if (!u) throw new HttpError(401, 'Sign in first')
  return u
}
const adminOnly = (u: User) => {
  if (u.role !== 'Admin') throw new HttpError(403, 'Admin only')
}
const session = (u: User) => ({ token: `demo.${u.email}`, refreshToken: `demo.${u.email}`, email: u.email, role: u.role })

function cartView(email: string) {
  const c = state.carts[email] ?? {}
  const lines = Object.entries(c).flatMap(([id, quantity]) => {
    const p = state.products.find((x) => x.id === Number(id))
    return p ? [{ productId: p.id, name: p.name, unitPrice: p.price, quantity, lineTotal: round(p.price * quantity) }] : []
  })
  return { lines, total: round(lines.reduce((s, l) => s + l.lineTotal, 0)), reservedUntilUtc: lines.length ? new Date(Date.now() + 15 * 60000).toISOString() : null }
}
const round = (n: number) => Math.round(n * 100) / 100
const note = (owner: string, subject: string, body: string) => state.notes.unshift({ id: nextId(), owner, subject, body, createdAtUtc: now() })

function reviewList(productId: number, me: string) {
  const reviews = state.reviews.filter((r) => r.productId === productId)
  const avg = reviews.length ? round(reviews.reduce((s, r) => s + r.rating, 0) / reviews.length) : 0
  return {
    reviews: reviews.map((r) => ({ id: r.id, productId, authorName: r.authorName, rating: r.rating, comment: r.comment, createdAtUtc: r.createdAtUtc, mine: r.owner === me, verifiedPurchase: state.orders.some((o) => o.owner === r.owner && o.status !== 'Cancelled' && o.items.some((i) => i.productId === productId)) })),
    averageRating: avg,
    count: reviews.length,
  }
}
const orderView = (o: Order) => ({ id: o.id, createdAtUtc: o.createdAtUtc, status: o.status, total: o.total, shippingAddress: o.shippingAddress, items: o.items, paymentReference: o.paymentReference })

function route(method: string, url: URL, body: Json, token: string | null): { status: number; body?: unknown } {
  const path = url.pathname.replace(/^\/api/, '')
  const seg = path.split('/').filter(Boolean)
  const ok = (b?: unknown) => ({ status: b === undefined ? 204 : 200, body: b })
  const is = (m: string, pattern: string) => method === m && new RegExp(`^${pattern}$`).test(path)
  const idAt = (i: number) => Number(seg[i])

  if (is('POST', '/auth/login')) {
    const u = state.users.find((x) => x.email === String(body.email ?? '').trim().toLowerCase())
    if (!u || String(body.password ?? '').length === 0) throw new HttpError(401, 'Invalid email or password (demo accounts: see the banner above)')
    return ok(session(u))
  }
  if (is('POST', '/auth/register')) {
    const email = String(body.email ?? '').trim().toLowerCase()
    if (state.users.some((x) => x.email === email)) throw new HttpError(409, 'That email is already registered')
    const u: User = { email, fullName: String(body.fullName ?? 'Customer'), role: 'Customer' }
    state.users.push(u)
    note(email, 'Welcome to the demo store', 'This is a simulated notification. No email is sent from the demo.')
    return ok(session(u))
  }
  if (is('POST', '/auth/refresh')) return ok(session(who(String(body.refreshToken ?? ''))))
  if (is('POST', '/auth/logout')) return ok()

  if (is('GET', '/products')) {
    const q = (url.searchParams.get('search') ?? '').toLowerCase()
    const page = Number(url.searchParams.get('page') ?? 1)
    const pageSize = Number(url.searchParams.get('pageSize') ?? 50)
    const all = state.products.filter((p) => !q || `${p.name} ${p.description} ${p.category}`.toLowerCase().includes(q))
    return ok({ items: all.slice((page - 1) * pageSize, page * pageSize), page, pageSize, totalCount: all.length })
  }
  const me = () => who(token)
  const validProduct = (b: Json) => {
    const name = String(b.name ?? '').trim()
    const price = Number(b.price)
    const stock = Number(b.stock)
    if (!name || !(price >= 0) || !(stock >= 0)) throw new HttpError(400, 'Name, a non-negative price and stock are required')
    return { name, description: String(b.description ?? ''), category: String(b.category ?? ''), price, stock }
  }
  if (is('POST', '/products')) {
    adminOnly(me())
    const p = { id: nextId(), ...validProduct(body) }
    state.products.push(p)
    return ok(p)
  }
  if (is('PUT', '/products/\\d+')) {
    adminOnly(me())
    const p = state.products.find((x) => x.id === idAt(1))
    if (!p) throw new HttpError(404, 'Product not found')
    Object.assign(p, validProduct(body))
    return ok(p)
  }
  if (is('DELETE', '/products/\\d+')) {
    adminOnly(me())
    state.products = state.products.filter((x) => x.id !== idAt(1))
    return ok()
  }
  if (is('GET', '/products/\\d+/reviews')) return ok(reviewList(idAt(1), token ? (state.users.find((u) => `demo.${u.email}` === token)?.email ?? '') : ''))
  if (is('PUT', '/products/\\d+/reviews')) {
    const u = me()
    const rating = Number(body.rating)
    if (!(rating >= 1 && rating <= 5)) throw new HttpError(400, 'Rating must be 1 to 5')
    const existing = state.reviews.find((r) => r.productId === idAt(1) && r.owner === u.email)
    const r = existing ?? { id: nextId(), productId: idAt(1), owner: u.email, authorName: u.fullName, rating, comment: '', createdAtUtc: now() }
    r.rating = rating
    r.comment = String(body.comment ?? '')
    if (!existing) state.reviews.push(r)
    return ok(reviewList(idAt(1), u.email).reviews.find((x) => x.id === r.id))
  }
  if (is('DELETE', '/products/\\d+/reviews')) {
    const u = me()
    state.reviews = state.reviews.filter((r) => !(r.productId === idAt(1) && r.owner === u.email))
    return ok()
  }

  if (is('GET', '/cart')) return ok(cartView(me().email))
  if (is('POST', '/cart/items')) {
    const u = me()
    const p = state.products.find((x) => x.id === Number(body.productId))
    if (!p) throw new HttpError(404, 'Product not found')
    const cart = (state.carts[u.email] ??= {})
    const qty = (cart[p.id] ?? 0) + Math.max(1, Number(body.quantity ?? 1))
    if (qty > p.stock) throw new HttpError(409, `Only ${p.stock} of ${p.name} in stock`)
    cart[p.id] = qty
    return ok(cartView(u.email))
  }
  if (is('PUT', '/cart/items/\\d+')) {
    const u = me()
    const p = state.products.find((x) => x.id === idAt(2))
    if (!p) throw new HttpError(404, 'Product not found')
    const qty = Number(body.quantity)
    if (qty > p.stock) throw new HttpError(409, `Only ${p.stock} of ${p.name} in stock`)
    const cart = (state.carts[u.email] ??= {})
    if (qty <= 0) delete cart[p.id]
    else cart[p.id] = qty
    return ok(cartView(u.email))
  }
  if (is('DELETE', '/cart/items/\\d+')) {
    const u = me()
    delete (state.carts[u.email] ??= {})[idAt(2)]
    return ok(cartView(u.email))
  }

  if (is('POST', '/orders/checkout')) {
    const u = me()
    const cart = cartView(u.email)
    if (!cart.lines.length) throw new HttpError(400, 'Your cart is empty')
    let address = String(body.shippingAddress ?? '').trim()
    if (body.addressId) {
      const a = state.addresses.find((x) => x.id === Number(body.addressId) && x.owner === u.email)
      if (!a) throw new HttpError(400, 'Address not found')
      address = `${a.line1}, ${a.city}, ${a.country}`
    }
    if (!address) throw new HttpError(400, 'A shipping address is required')
    for (const l of cart.lines) {
      const p = state.products.find((x) => x.id === l.productId)!
      if (l.quantity > p.stock) throw new HttpError(409, `Only ${p.stock} of ${p.name} in stock`)
    }
    for (const l of cart.lines) state.products.find((x) => x.id === l.productId)!.stock -= l.quantity
    const o: Order = { id: nextId(), owner: u.email, createdAtUtc: now(), status: 'Pending', total: cart.total, shippingAddress: address, items: cart.lines.map((l) => ({ productId: l.productId, productName: l.name, unitPrice: l.unitPrice, quantity: l.quantity })), paymentReference: null }
    state.orders.unshift(o)
    state.carts[u.email] = {}
    note(u.email, `Order #${o.id} placed`, 'Simulated notification. Pay with the simulated token on the My orders page.')
    return ok(orderView(o))
  }
  if (is('GET', '/orders')) {
    const u = me()
    return ok(state.orders.filter((o) => o.owner === u.email).map(orderView))
  }
  if (is('POST', '/orders/\\d+/pay')) {
    const u = me()
    const o = state.orders.find((x) => x.id === idAt(1) && x.owner === u.email)
    if (!o) throw new HttpError(404, 'Order not found')
    if (o.status !== 'Pending') throw new HttpError(409, 'Only pending orders can be paid')
    const t = String(body.paymentToken ?? '')
    if (!t) throw new HttpError(400, 'A payment token is required')
    if (t === 'tok_decline') throw new HttpError(402, 'Payment declined (simulated)')
    o.status = 'Paid'
    o.paymentReference = `sim_${Math.random().toString(16).slice(2, 12)}`
    note(u.email, `Payment received for order #${o.id}`, 'Simulated payment. No money moved.')
    return ok(orderView(o))
  }

  if (is('GET', '/admin/summary')) {
    adminOnly(me())
    const paid = state.orders.filter((o) => o.status !== 'Pending' && o.status !== 'Cancelled')
    return ok({ productCount: state.products.length, orderCount: state.orders.length, revenue: round(paid.reduce((s, o) => s + o.total, 0)), lowStockProducts: state.products.filter((p) => p.stock <= 5).length })
  }
  if (is('GET', '/admin/orders')) {
    adminOnly(me())
    return ok(state.orders.map(orderView))
  }
  if (is('PUT', '/admin/orders/\\d+/status')) {
    adminOnly(me())
    const o = state.orders.find((x) => x.id === idAt(2))
    if (!o) throw new HttpError(404, 'Order not found')
    o.status = String(body.status)
    note(o.owner, `Order #${o.id} is now ${o.status}`, 'Simulated status notification.')
    return ok(orderView(o))
  }

  if (is('GET', '/wishlist')) {
    const u = me()
    return ok((state.wishlists[u.email] ?? []).flatMap((id) => state.products.filter((p) => p.id === id)))
  }
  if (is('PUT', '/wishlist/\\d+')) {
    const u = me()
    const list = (state.wishlists[u.email] ??= [])
    if (!list.includes(idAt(1))) list.push(idAt(1))
    return ok()
  }
  if (is('DELETE', '/wishlist/\\d+')) {
    const u = me()
    state.wishlists[u.email] = (state.wishlists[u.email] ?? []).filter((id) => id !== idAt(1))
    return ok()
  }

  const addrInput = (b: Json) => {
    const line1 = String(b.line1 ?? '').trim()
    const city = String(b.city ?? '').trim()
    if (!line1 || !city) throw new HttpError(400, 'Street and city are required')
    return { label: String(b.label ?? 'Address'), line1, city, country: String(b.country ?? ''), isDefault: Boolean(b.isDefault) }
  }
  const addrView = (a: Addr) => ({ id: a.id, label: a.label, line1: a.line1, city: a.city, country: a.country, isDefault: a.isDefault })
  const setDefault = (a: Addr) => {
    if (a.isDefault) state.addresses.filter((x) => x.owner === a.owner && x.id !== a.id).forEach((x) => (x.isDefault = false))
  }
  if (is('GET', '/addresses')) return ok(state.addresses.filter((a) => a.owner === me().email).map(addrView))
  if (is('POST', '/addresses')) {
    const u = me()
    const a: Addr = { id: nextId(), owner: u.email, ...addrInput(body) }
    if (!state.addresses.some((x) => x.owner === u.email)) a.isDefault = true
    state.addresses.push(a)
    setDefault(a)
    return ok(addrView(a))
  }
  if (is('PUT', '/addresses/\\d+')) {
    const u = me()
    const a = state.addresses.find((x) => x.id === idAt(1) && x.owner === u.email)
    if (!a) throw new HttpError(404, 'Address not found')
    Object.assign(a, addrInput(body))
    setDefault(a)
    return ok(addrView(a))
  }
  if (is('DELETE', '/addresses/\\d+')) {
    const u = me()
    state.addresses = state.addresses.filter((x) => !(x.id === idAt(1) && x.owner === u.email))
    return ok()
  }
  if (is('GET', '/notifications')) return ok(state.notes.filter((n) => n.owner === me().email).map((n) => ({ id: n.id, subject: n.subject, body: n.body, createdAtUtc: n.createdAtUtc })))

  throw new HttpError(404, `No demo route for ${method} ${path}`)
}

/** Handle one request the way the API would. Exported for tests. */
export function handleDemoRequest(method: string, rawUrl: string, bodyText: string | undefined, token: string | null): Response {
  try {
    const url = new URL(rawUrl, 'http://demo.local')
    const body = bodyText ? (JSON.parse(bodyText) as Json) : {}
    const result = route(method.toUpperCase(), url, body, token)
    save()
    if (result.status === 204) return new Response(null, { status: 204 })
    return new Response(JSON.stringify(result.body), { status: result.status, headers: { 'Content-Type': 'application/json' } })
  } catch (e) {
    const status = e instanceof HttpError ? e.status : 500
    const detail = e instanceof Error ? e.message : 'Demo error'
    return new Response(JSON.stringify({ title: 'Request failed', status, detail }), { status, headers: { 'Content-Type': 'application/problem+json' } })
  }
}

export function productPhoto(productId: number): string {
  const p = state.products.find((x) => x.id === productId)
  const photo = p && photos[p.name]
  if (photo) return photo
  const initial = encodeURIComponent((p?.name ?? '?').slice(0, 2).toUpperCase())
  return `data:image/svg+xml;utf8,${`<svg xmlns='http://www.w3.org/2000/svg' width='300' height='200'><rect width='300' height='200' fill='%23dbe4f0'/><text x='150' y='115' font-size='56' text-anchor='middle' fill='%2334507a' font-family='sans-serif'>${initial}</text></svg>`}`
}

export function installDemoApi() {
  const realFetch = window.fetch.bind(window)
  window.fetch = async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url
    if (!url.startsWith('/api/')) return realFetch(input, init)
    const headers = new Headers(init?.headers)
    const auth = headers.get('Authorization')
    await new Promise((r) => setTimeout(r, 120))
    return handleDemoRequest(init?.method ?? 'GET', url, typeof init?.body === 'string' ? init.body : undefined, auth?.replace(/^Bearer /, '') ?? null)
  }
}
