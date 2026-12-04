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
