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
    expect((await call('GET', '/api/admin/summary', DEMO_ADMIN)).json.productCount).toBe(4)
    expect((await call('GET', '/api/admin/summary', null)).status).toBe(401)
  })
})
