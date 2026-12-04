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
const KEY = 'ecommerce.demo.state.v2'
const now = () => new Date().toISOString()

type Line = [number, number]
const NAMES = ['Nour', 'Omar', 'Salma', 'Youssef', 'Mariam', 'Karim', 'Laila', 'Hassan']

/** Extra past orders from other (fictional) customers, spread over two weeks so the admin charts have data. */
function history(ago: (d: number) => string): Order[] {
  const spec: [number, string, Line[]][] = [
    [13, 'Delivered', [[7, 1]]], [12, 'Delivered', [[9, 2], [1, 1]]], [11, 'Delivered', [[13, 1]]],
    [10, 'Delivered', [[15, 1], [16, 1]]], [9, 'Delivered', [[8, 1]]], [8, 'Cancelled', [[10, 2]]],
    [7, 'Delivered', [[11, 1], [12, 1]]], [5, 'Delivered', [[3, 1]]], [4, 'Shipped', [[7, 2]]],
    [3, 'Shipped', [[14, 2], [5, 1]]], [2, 'Paid', [[6, 1]]], [1, 'Paid', [[13, 1], [12, 1]]],
    [1, 'Paid', [[9, 1]]], [0.2, 'Pending', [[15, 1]]],
  ]
  return spec.map(([d, status, lines], i) => {
    const items = lines.map(([productId, quantity]) => {
      const p = BASE_PRODUCTS.find((x) => x.id === productId)!
      return { productId, productName: p.name, unitPrice: p.price, quantity }
    })
    return { id: 10 + i, owner: `shopper${i + 1}@demo.example`, createdAtUtc: ago(d), status, total: round(items.reduce((s, it) => s + it.unitPrice * it.quantity, 0)), shippingAddress: `${i + 3} Demo Street, Alexandria, Egypt`, items, paymentReference: status === 'Pending' || status === 'Cancelled' ? null : `sim_hist${String(i).padStart(4, '0')}` }
  })
}

function seedReviews(ago: (d: number) => string): Review[] {
  const spec: [number, number, string][] = [
    [2, 5, 'Great typing feel for the price.'], [2, 4, 'Solid keyboard, a bit loud.'], [1, 4, 'Does the job, battery lasts.'],
    [3, 5, 'Sharp and bright, easy setup.'], [3, 4, 'Great colours for the price.'], [7, 5, 'Comfortable for long calls.'],
    [7, 4, 'Good sound and battery.'], [8, 5, 'Very clear for editing.'], [9, 4, 'Loud enough for the garden.'],
    [9, 3, 'Fine, bass is average.'], [10, 3, 'Good but the case is bulky.'], [11, 5, 'Clean voice, plug and play.'],
    [12, 4, 'Nice warm light.'], [13, 5, 'Comfortable and sturdy.'], [13, 4, 'Great chair, assembly takes a while.'],
    [14, 4, 'Works with every game I tried.'], [15, 4, 'Tracks sleep and steps well.'], [16, 5, 'Battery lasts forever.'],
    [5, 5, 'Folds flat, very stable.'], [6, 4, 'Sharp picture in daylight.'],
  ]
  return spec.map(([productId, rating, comment], i) => ({ id: 20 + i, productId, owner: `reviewer${i}@demo.example`, authorName: NAMES[i % NAMES.length], rating, comment, createdAtUtc: ago(1 + (i % 12)) }))
}

const BASE_PRODUCTS: P[] = [
  { id: 1, name: 'Wireless Mouse', description: '', category: '', price: 19.99, stock: 0 },
  { id: 3, name: '27-inch Monitor', description: '', category: '', price: 249, stock: 0 },
  { id: 5, name: 'Foldable Laptop Stand', description: '', category: '', price: 29, stock: 0 },
  { id: 6, name: 'HD Webcam', description: '', category: '', price: 54.9, stock: 0 },
  { id: 7, name: 'Wireless Headphones', description: '', category: '', price: 89, stock: 0 },
  { id: 8, name: 'Studio Headphones', description: '', category: '', price: 129, stock: 0 },
  { id: 9, name: 'Bluetooth Speaker', description: '', category: '', price: 59.9, stock: 0 },
  { id: 10, name: 'Wireless Earbuds', description: '', category: '', price: 49.5, stock: 0 },
  { id: 11, name: 'USB Microphone', description: '', category: '', price: 74, stock: 0 },
  { id: 12, name: 'Desk Lamp', description: '', category: '', price: 24.9, stock: 0 },
  { id: 13, name: 'Office Chair', description: '', category: '', price: 189, stock: 0 },
  { id: 14, name: 'Game Controller', description: '', category: '', price: 27.5, stock: 0 },
  { id: 15, name: 'Smartwatch', description: '', category: '', price: 119, stock: 0 },
  { id: 16, name: 'Fitness Band', description: '', category: '', price: 39.9, stock: 0 },
]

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
      { id: 5, name: 'Foldable Laptop Stand', description: 'Adjustable aluminium stand for laptops up to 17 inches', category: 'Accessories', price: 29, stock: 40 },
      { id: 6, name: 'HD Webcam', description: '1080p webcam with a built-in microphone', category: 'Accessories', price: 54.9, stock: 18 },
      { id: 7, name: 'Wireless Headphones', description: 'Bluetooth over-ear headphones, 30 hour battery', category: 'Audio', price: 89, stock: 22 },
      { id: 8, name: 'Studio Headphones', description: 'Wired closed-back headphones for mixing and editing', category: 'Audio', price: 129, stock: 12 },
      { id: 9, name: 'Bluetooth Speaker', description: 'Portable waterproof speaker', category: 'Audio', price: 59.9, stock: 30 },
      { id: 10, name: 'Wireless Earbuds', description: 'True wireless earbuds with a charging case', category: 'Audio', price: 49.5, stock: 3 },
      { id: 11, name: 'USB Microphone', description: 'Cardioid USB microphone for calls and streaming', category: 'Audio', price: 74, stock: 15 },
      { id: 12, name: 'Desk Lamp', description: 'Adjustable desk lamp with a warm light', category: 'Home Office', price: 24.9, stock: 35 },
      { id: 13, name: 'Office Chair', description: 'Ergonomic chair with adjustable height', category: 'Home Office', price: 189, stock: 8 },
      { id: 14, name: 'Game Controller', description: 'Wired gamepad for PC', category: 'Gaming', price: 27.5, stock: 45 },
      { id: 15, name: 'Smartwatch', description: 'Fitness and notification watch with heart rate sensor', category: 'Wearables', price: 119, stock: 14 },
      { id: 16, name: 'Fitness Band', description: 'Slim activity tracker with a 14 day battery', category: 'Wearables', price: 39.9, stock: 28 },
    ],
    carts: {},
    orders: [
      { id: 1, owner: DEMO_CUSTOMER, createdAtUtc: ago(6), status: 'Delivered', total: 99.89, shippingAddress: '12 Nile Corniche, Cairo, Egypt', items: [{ productId: 2, productName: 'Mechanical Keyboard', unitPrice: 79.9, quantity: 1 }, { productId: 1, productName: 'Wireless Mouse', unitPrice: 19.99, quantity: 1 }], paymentReference: 'sim_demo0001' },
      { id: 2, owner: DEMO_CUSTOMER, createdAtUtc: ago(2), status: 'Shipped', total: 249, shippingAddress: '12 Nile Corniche, Cairo, Egypt', items: [{ productId: 3, productName: '27-inch Monitor', unitPrice: 249, quantity: 1 }], paymentReference: 'sim_demo0002' },
      { id: 3, owner: DEMO_CUSTOMER, createdAtUtc: ago(0.1), status: 'Pending', total: 34.5, shippingAddress: '12 Nile Corniche, Cairo, Egypt', items: [{ productId: 4, productName: 'USB-C Hub', unitPrice: 34.5, quantity: 1 }], paymentReference: null },
      ...history(ago),
    ],
    reviews: seedReviews(ago),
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
function round(n: number) {
  return Math.round(n * 100) / 100
}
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
const RANK: Record<string, number> = { Pending: 0, Paid: 1, Shipped: 2, Delivered: 3 }
function timeline(o: Order) {
  if (o.status === 'Cancelled') return [{ step: 'Order placed', reached: true, atUtc: o.createdAtUtc }, { step: 'Cancelled', reached: true, atUtc: null }]
  const r = RANK[o.status] ?? 0
  return [
    { step: 'Order placed', reached: true, atUtc: o.createdAtUtc },
    { step: 'Payment received', reached: r >= 1, atUtc: null },
    { step: 'Shipped', reached: r >= 2, atUtc: null },
    { step: 'Delivered', reached: r >= 3, atUtc: null },
  ]
}
const orderView = (o: Order) => {
  const subtotal = round(o.items.reduce((s, i) => s + i.unitPrice * i.quantity, 0))
  return { id: o.id, createdAtUtc: o.createdAtUtc, status: o.status, total: o.total, shippingAddress: o.shippingAddress, items: o.items, paymentReference: o.paymentReference, subtotal, discount: round(subtotal - o.total), timeline: timeline(o) }
}

const COUPONS = [
  { code: 'WELCOME10', percent: 10, amount: 0, min: 0 },
  { code: 'TECH15', percent: 15, amount: 0, min: 50 },
  { code: 'SAVE20', percent: 0, amount: 20, min: 100 },
]
function couponDiscount(code: string, subtotal: number): { code: string; discount: number } {
  const c = COUPONS.find((x) => x.code === code.trim().toUpperCase())
  if (!c) throw new HttpError(400, 'That coupon code is not valid.')
  if (subtotal < c.min) throw new HttpError(400, `${c.code} needs a subtotal of at least ${c.min.toFixed(2)} USD.`)
  const d = c.percent > 0 ? round((subtotal * c.percent) / 100) : c.amount
  return { code: c.code, discount: Math.min(d, subtotal) }
}
function ratingOf(productId: number) {
  const rs = state.reviews.filter((r) => r.productId === productId)
  return { averageRating: rs.length ? Math.round((rs.reduce((s, r) => s + r.rating, 0) / rs.length) * 10) / 10 : 0, reviewCount: rs.length }
}
const withRating = (p: P) => ({ ...p, ...ratingOf(p.id) })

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
    const category = (url.searchParams.get('category') ?? '').toLowerCase()
    const num = (k: string) => (url.searchParams.has(k) ? Number(url.searchParams.get(k)) : undefined)
    const [minPrice, maxPrice, minRating] = [num('minPrice'), num('maxPrice'), num('minRating')]
    const sort = url.searchParams.get('sort') ?? 'name'
    const page = Number(url.searchParams.get('page') ?? 1)
    const pageSize = Math.min(100, Number(url.searchParams.get('pageSize') ?? 20))
    const all = state.products
      .filter((p) => !q || `${p.name} ${p.description}`.toLowerCase().includes(q))
      .filter((p) => !category || p.category.toLowerCase() === category)
      .filter((p) => (minPrice === undefined || p.price >= minPrice) && (maxPrice === undefined || p.price <= maxPrice))
      .map(withRating)
      .filter((p) => minRating === undefined || p.averageRating >= minRating)
    const byName = (a: P, b: P) => a.name.localeCompare(b.name)
    all.sort(
      sort === 'price_asc' ? (a, b) => a.price - b.price || a.id - b.id
      : sort === 'price_desc' ? (a, b) => b.price - a.price || a.id - b.id
      : sort === 'rating' ? (a, b) => b.averageRating - a.averageRating || byName(a, b)
      : sort === 'newest' ? (a, b) => b.id - a.id
      : byName,
    )
    return ok({ items: all.slice((page - 1) * pageSize, page * pageSize), page, pageSize, totalCount: all.length })
  }
  if (is('GET', '/products/categories')) {
    const counts = new Map<string, number>()
    state.products.forEach((p) => counts.set(p.category, (counts.get(p.category) ?? 0) + 1))
    return ok([...counts].sort(([a], [b]) => a.localeCompare(b)).map(([name, count]) => ({ name, count })))
  }
  if (is('GET', '/products/\\d+')) {
    const p = state.products.find((x) => x.id === idAt(1))
    if (!p) throw new HttpError(404, 'Product not found')
    return ok(withRating(p))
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
  if (is('POST', '/cart/quote')) {
    const u = me()
    const cart = cartView(u.email)
    const code = String(body.couponCode ?? '').trim()
    if (!code || !cart.lines.length) return ok(cart)
    const { code: normal, discount } = couponDiscount(code, cart.total)
    return ok({ ...cart, total: round(cart.total - discount), discount, couponCode: normal })
  }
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
    const code = String(body.couponCode ?? '').trim()
    const discount = code ? couponDiscount(code, cart.total).discount : 0
    for (const l of cart.lines) {
      const p = state.products.find((x) => x.id === l.productId)!
      if (l.quantity > p.stock) throw new HttpError(409, `Only ${p.stock} of ${p.name} in stock`)
    }
    for (const l of cart.lines) state.products.find((x) => x.id === l.productId)!.stock -= l.quantity
    const o: Order = { id: nextId(), owner: u.email, createdAtUtc: now(), status: 'Pending', total: round(cart.total - discount), shippingAddress: address, items: cart.lines.map((l) => ({ productId: l.productId, productName: l.name, unitPrice: l.unitPrice, quantity: l.quantity })), paymentReference: null }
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
    const paid = state.orders.filter((o) => o.status !== 'Cancelled')
    return ok({ productCount: state.products.length, orderCount: state.orders.length, revenue: round(paid.reduce((s, o) => s + o.total, 0)), lowStockProducts: state.products.filter((p) => p.stock <= 5).length })
  }
  if (is('GET', '/admin/analytics')) {
    adminOnly(me())
    const counted = state.orders.filter((o) => o.status !== 'Cancelled')
    const start = new Date()
    start.setUTCHours(0, 0, 0, 0)
    const revenueByDay = Array.from({ length: 14 }, (_, i) => {
      const day = new Date(start.getTime() - (13 - i) * 86400000).toISOString().slice(0, 10)
      const of = counted.filter((o) => o.createdAtUtc.slice(0, 10) === day)
      return { date: day, revenue: round(of.reduce((s, o) => s + o.total, 0)), orders: of.length }
    })
    const byProduct = new Map<string, { units: number; revenue: number }>()
    counted.flatMap((o) => o.items).forEach((i) => {
      const cur = byProduct.get(i.productName) ?? { units: 0, revenue: 0 }
      byProduct.set(i.productName, { units: cur.units + i.quantity, revenue: round(cur.revenue + i.unitPrice * i.quantity) })
    })
    const topProducts = [...byProduct].map(([name, v]) => ({ name, ...v })).sort((a, b) => b.revenue - a.revenue).slice(0, 5)
    const counts = new Map<string, number>()
    state.orders.forEach((o) => counts.set(o.status, (counts.get(o.status) ?? 0) + 1))
    const ordersByStatus = [...counts].sort(([a], [b]) => a.localeCompare(b)).map(([status, count]) => ({ status, count }))
    return ok({ revenueByDay, topProducts, ordersByStatus })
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

/** Photo gallery for a product; products without photos (added in the admin) get a generated placeholder. */
export function productImages(productId: number): string[] {
  const p = state.products.find((x) => x.id === productId)
  const list = p && photos[p.name]
  if (list && list.length) return list
  const initial = encodeURIComponent((p?.name ?? '?').slice(0, 2).toUpperCase())
  return [`data:image/svg+xml;utf8,${`<svg xmlns='http://www.w3.org/2000/svg' width='300' height='200'><rect width='300' height='200' fill='%23dbe4f0'/><text x='150' y='115' font-size='56' text-anchor='middle' fill='%2334507a' font-family='sans-serif'>${initial}</text></svg>`}`]
}
export const productPhoto = (productId: number): string => productImages(productId)[0]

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
