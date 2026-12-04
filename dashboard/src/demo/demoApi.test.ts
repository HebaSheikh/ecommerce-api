import { beforeEach, describe, expect, it } from 'vitest'
import { DEMO_ADMIN, DEMO_CUSTOMER, handleDemoRequest, resetDemo } from './demoApi'

const call = async (method: string, url: string, user: string | null, body?: unknown) => {
  const r = handleDemoRequest(method, url, body ? JSON.stringify(body) : undefined, user ? `demo.${user}` : null)
  return { status: r.status, json: r.status === 204 ? null : await r.json() }
}

describe('demo API', () => {
  beforeEach(() => resetDemo())

  it('logs the demo accounts in and rejects unknown emails', async () => {
    expect((await call('POST', '/api/auth/login', null, { email: DEMO_ADMIN, password: 'x' })).json.role).toBe('Admin')
    expect((await call('POST', '/api/auth/login', null, { email: 'nobody@x.y', password: 'x' })).status).toBe(401)
  })

  it('runs a cart, checkout and simulated payment, including a decline', async () => {
    await call('POST', '/api/cart/items', DEMO_CUSTOMER, { productId: 1, quantity: 2 })
    const order = (await call('POST', '/api/orders/checkout', DEMO_CUSTOMER, { shippingAddress: '1 Test St' })).json
    expect(order.total).toBeCloseTo(39.98)
    expect((await call('POST', `/api/orders/${order.id}/pay`, DEMO_CUSTOMER, { paymentToken: 'tok_decline' })).status).toBe(402)
    const paid = (await call('POST', `/api/orders/${order.id}/pay`, DEMO_CUSTOMER, { paymentToken: 'tok_demo' })).json
    expect(paid.status).toBe('Paid')
    expect(paid.paymentReference).toMatch(/^sim_/)
  })

  it('refuses to add more than the stock', async () => {
    expect((await call('POST', '/api/cart/items', DEMO_CUSTOMER, { productId: 4, quantity: 9 })).status).toBe(409)
  })

  it('keeps admin routes admin only', async () => {
    expect((await call('GET', '/api/admin/summary', DEMO_CUSTOMER)).status).toBe(403)
    expect((await call('GET', '/api/admin/summary', DEMO_ADMIN)).json.productCount).toBe(16)
    expect((await call('GET', '/api/admin/summary', null)).status).toBe(401)
  })

  it('filters, sorts and pages the catalogue', async () => {
    const all = (await call('GET', '/api/products?pageSize=50', DEMO_CUSTOMER)).json
    expect(all.totalCount).toBe(16)
    const cheap = (await call('GET', '/api/products?maxPrice=30&sort=price_asc&pageSize=50', DEMO_CUSTOMER)).json
    expect(cheap.items.length).toBeGreaterThan(0)
    const prices = cheap.items.map((p: { price: number }) => p.price)
    expect(prices).toEqual([...prices].sort((a: number, b: number) => a - b))
    expect(Math.max(...prices)).toBeLessThanOrEqual(30)
    const page = (await call('GET', '/api/products?pageSize=5&page=2', DEMO_CUSTOMER)).json
    expect(page.items).toHaveLength(5)
    const cats = (await call('GET', '/api/products/categories', DEMO_CUSTOMER)).json
    expect(cats.length).toBe(6)
  })

  it('applies a coupon at checkout and reports analytics to admins', async () => {
    await call('POST', '/api/cart/items', DEMO_CUSTOMER, { productId: 1, quantity: 1 })
    const quote = await call('POST', '/api/cart/quote', DEMO_CUSTOMER, { couponCode: 'WELCOME10' })
    expect(quote.status).toBe(200)
    expect(quote.json.discount).toBeGreaterThan(0)
    const order = (await call('POST', '/api/orders/checkout', DEMO_CUSTOMER, { shippingAddress: '1 Test St', couponCode: 'WELCOME10' })).json
    expect(order.discount).toBeGreaterThan(0)
    expect(order.total).toBeCloseTo(order.subtotal - order.discount)
    expect(order.timeline[0].step).toBe('Order placed')
    expect((await call('GET', '/api/admin/analytics', DEMO_CUSTOMER)).status).toBe(403)
    expect((await call('GET', '/api/admin/analytics', DEMO_ADMIN)).status).toBe(200)
  })
})
