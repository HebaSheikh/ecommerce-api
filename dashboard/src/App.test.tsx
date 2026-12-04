import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import { tokenStore } from './api'

function respond(routes: Record<string, unknown>) {
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url: string) => {
      const key = Object.keys(routes).find((k) => url.startsWith(k))
      return { ok: key !== undefined, status: key ? 200 : 404, json: async () => (key ? routes[key] : { detail: 'nope' }) }
    }),
  )
}

afterEach(() => vi.unstubAllGlobals())

describe('App', () => {
  it('shows the login form when signed out', () => {
    render(<App />)
    expect(screen.getByRole('button', { name: 'Sign in' })).toBeInTheDocument()
  })

  it('logs in and shows the summary', async () => {
    respond({
      '/api/auth/login': { token: 't', email: 'admin@x.y', role: 'Admin' },
      '/api/admin/summary': { productCount: 4, orderCount: 2, revenue: 99.5, lowStockProducts: 1 },
    })
    render(<App />)
    await userEvent.type(screen.getByLabelText('Email'), 'admin@x.y')
    await userEvent.type(screen.getByLabelText('Password'), 'secret')
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))
    expect(await screen.findByText('$99.50')).toBeInTheDocument()
    expect(tokenStore.get()).toBe('t')
  })

  it('lists products on the Products tab', async () => {
    tokenStore.set('t')
    respond({
      '/api/admin/summary': { productCount: 1, orderCount: 0, revenue: 0, lowStockProducts: 0 },
      '/api/products': { items: [{ id: 1, name: 'Wireless Mouse', description: '', category: 'Accessories', price: 19.99, stock: 50 }], page: 1, pageSize: 50, totalCount: 1 },
    })
    render(<App />)
    await userEvent.click(screen.getByRole('button', { name: 'Products' }))
    expect(await screen.findByText('Wireless Mouse')).toBeInTheDocument()
  })

  it('lists orders and lets an admin change status', async () => {
    tokenStore.set('t')
    respond({
      '/api/admin/summary': { productCount: 1, orderCount: 1, revenue: 5, lowStockProducts: 0 },
      '/api/admin/orders': [{ id: 7, createdAtUtc: '2026-12-01T10:00:00Z', status: 'Pending', total: 5, shippingAddress: '1 Main St', items: [{ productId: 1, productName: 'Pen', unitPrice: 5, quantity: 1 }] }],
    })
    render(<App />)
    await userEvent.click(screen.getByRole('button', { name: 'Orders' }))
    expect(await screen.findByText('1 x Pen')).toBeInTheDocument()
    expect(screen.getByLabelText('Status of order 7')).toHaveValue('Pending')
  })
})

describe('Storefront', () => {
  it('lets a customer register, see products and add one to the cart', async () => {
    const calls: string[] = []
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string, init?: RequestInit) => {
        calls.push(`${init?.method ?? 'GET'} ${url}`)
        const json = (body: unknown) => ({ ok: true, status: 200, json: async () => body })
        if (url.startsWith('/api/auth/register')) return json({ token: 't', email: 'c@x.y', role: 'Customer', refreshToken: 'r' })
        if (url.startsWith('/api/products/categories')) return json([])
        if (url.startsWith('/api/products')) return json({ items: [{ id: 3, name: 'USB-C Hub', description: 'Hub', category: 'Accessories', price: 34.5, stock: 3 }], page: 1, pageSize: 50, totalCount: 1 })
        if (url.startsWith('/api/cart')) return json({ lines: [], total: 0 })
        return { ok: false, status: 404, json: async () => ({ detail: 'nope' }) }
      }),
    )
    tokenStore.clear()
    render(<App />)
    await userEvent.click(screen.getByRole('button', { name: 'New customer? Create an account' }))
    await userEvent.type(screen.getByLabelText('Full name'), 'Cara')
    await userEvent.type(screen.getByLabelText('Email'), 'c@x.y')
    await userEvent.type(screen.getByLabelText('Password'), 'Passw0rd!')
    await userEvent.click(screen.getByRole('button', { name: 'Create account' }))
    await userEvent.click(await screen.findByRole('button', { name: 'Shop' }))
    expect(await screen.findByText('USB-C Hub')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Summary' })).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Add USB-C Hub to cart' }))
    expect(await screen.findByText('USB-C Hub added to your cart.')).toBeInTheDocument()
    expect(calls).toContain('POST /api/cart/items')
    tokenStore.clear()
  })

  it('shows a customer their orders and pays a pending one with the simulated provider', async () => {
    tokenStore.set('t')
    tokenStore.setRole('Customer')
    const order = { id: 9, createdAtUtc: '2026-12-01T10:00:00Z', status: 'Pending', total: 20, shippingAddress: 'x', items: [{ productId: 1, productName: 'Pen', unitPrice: 20, quantity: 1 }] }
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string, init?: RequestInit) => {
        const json = (body: unknown) => ({ ok: true, status: 200, json: async () => body })
        if (url.startsWith('/api/orders/9/pay') && init?.method === 'POST') return json({ ...order, status: 'Paid', paymentReference: 'sim_abc' })
        if (url.startsWith('/api/orders')) return json([order])
        if (url.startsWith('/api/cart')) return json({ lines: [], total: 0 })
        if (url.startsWith('/api/products/categories')) return json([])
        if (url.startsWith('/api/products')) return json({ items: [], page: 1, pageSize: 50, totalCount: 0 })
        return { ok: false, status: 404, json: async () => ({}) }
      }),
    )
    render(<App />)
    await userEvent.click(screen.getByRole('button', { name: 'My orders' }))
    expect(await screen.findByText('Payments here are simulated. No real money or card is involved.')).toBeInTheDocument()
    await userEvent.click(await screen.findByRole('button', { name: 'Pay (simulated)' }))
    expect(await screen.findByText('Payment ref sim_abc')).toBeInTheDocument()
    tokenStore.clear()
  })
})
