import { afterEach, describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import App from './App'
import { tokenStore } from './api'

const product = { id: 3, name: 'USB-C Hub', description: 'Hub', category: 'Accessories', price: 34.5, stock: 3 }
const paged = { items: [product], page: 1, pageSize: 50, totalCount: 1 }

function customerSession() {
  tokenStore.set('t')
  tokenStore.setRole('Customer')
}

function json(body: unknown) {
  return { ok: true, status: 200, json: async () => body }
}

afterEach(() => {
  vi.unstubAllGlobals()
  tokenStore.clear()
})

describe('Storefront extras', () => {
  it('shows the wishlist tab and saves a product to it', async () => {
    customerSession()
    const calls: string[] = []
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string, init?: RequestInit) => {
        calls.push(`${init?.method ?? 'GET'} ${url}`)
        if (url.startsWith('/api/wishlist') && init?.method === 'PUT') return { ok: true, status: 204, json: async () => ({}) }
        if (url.startsWith('/api/wishlist')) return json([])
        if (url.startsWith('/api/cart')) return json({ lines: [], total: 0 })
        if (url.startsWith('/api/products/categories')) return json([])
        if (url.startsWith('/api/products')) return json(paged)
        return { ok: false, status: 404, json: async () => ({}) }
      }),
    )
    render(<App />)
    await userEvent.click(await screen.findByRole('button', { name: 'Shop' }))
    expect(await screen.findByText('USB-C Hub')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Add USB-C Hub to wishlist' }))
    expect(calls).toContain('PUT /api/wishlist/3')
    expect(await screen.findByText('USB-C Hub saved to your wishlist.')).toBeInTheDocument()
  })

  it('opens product details, loads reviews and submits one', async () => {
    customerSession()
    const calls: string[] = []
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string, init?: RequestInit) => {
        calls.push(`${init?.method ?? 'GET'} ${url}`)
        if (url.startsWith('/api/products/3/reviews') && init?.method === 'PUT') {
          return json({ id: 1, productId: 3, authorName: 'Cara', rating: 5, comment: 'Great', createdAtUtc: '2026-12-01T10:00:00Z', verifiedPurchase: true, mine: true })
        }
        if (url.startsWith('/api/products/3/reviews')) return json({ reviews: [], averageRating: 0, count: 0 })
        if (url.startsWith('/api/products/3')) return json(product)
        if (url.startsWith('/api/wishlist')) return json([])
        if (url.startsWith('/api/cart')) return json({ lines: [], total: 0 })
        if (url.startsWith('/api/products/categories')) return json([])
        if (url.startsWith('/api/products')) return json(paged)
        return { ok: false, status: 404, json: async () => ({}) }
      }),
    )
    render(<App />)
    await userEvent.click(await screen.findByRole('button', { name: 'Shop' }))
    await userEvent.click(await screen.findByRole('button', { name: 'View details of USB-C Hub' }))
    expect(await screen.findByText('No reviews yet.')).toBeInTheDocument()
    await userEvent.type(screen.getByLabelText('Review comment'), 'Great')
    await userEvent.click(screen.getByRole('button', { name: 'Submit review' }))
    expect(calls).toContain('PUT /api/products/3/reviews')
    expect(await screen.findByText('Your review was saved.')).toBeInTheDocument()
  })

  it('shows the reservation countdown on the cart page', async () => {
    customerSession()
    const until = new Date(Date.now() + 29 * 60 * 1000).toISOString()
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string) => {
        if (url.startsWith('/api/addresses')) return json([])
        if (url.startsWith('/api/cart')) {
          return json({ lines: [{ productId: 3, name: 'USB-C Hub', unitPrice: 34.5, quantity: 1, lineTotal: 34.5 }], total: 34.5, reservedUntilUtc: until })
        }
        if (url.startsWith('/api/products/categories')) return json([])
        if (url.startsWith('/api/products')) return json(paged)
        return { ok: false, status: 404, json: async () => ({}) }
      }),
    )
    render(<App />)
    await userEvent.click(await screen.findByRole('button', { name: /Cart/ }))
    expect(await screen.findByRole('timer')).toHaveTextContent(/reserved for 28:\d\d|reserved for 29:00/)
  })

  it('checks out with a saved address', async () => {
    customerSession()
    const bodies: string[] = []
    const until = new Date(Date.now() + 30 * 60 * 1000).toISOString()
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string, init?: RequestInit) => {
        if (init?.body) bodies.push(String(init.body))
        if (url.startsWith('/api/orders/checkout')) {
          return json({ id: 5, createdAtUtc: '2026-12-01T10:00:00Z', status: 'Pending', total: 34.5, shippingAddress: '1 Main St', items: [] })
        }
        if (url.startsWith('/api/addresses')) {
          return json([{ id: 7, label: 'Home', line1: '1 Main St', city: 'Cairo', country: 'Egypt', isDefault: true }])
        }
        if (url.startsWith('/api/orders')) return json([])
        if (url.startsWith('/api/cart')) {
          return json({ lines: [{ productId: 3, name: 'USB-C Hub', unitPrice: 34.5, quantity: 1, lineTotal: 34.5 }], total: 34.5, reservedUntilUtc: until })
        }
        if (url.startsWith('/api/products/categories')) return json([])
        if (url.startsWith('/api/products')) return json(paged)
        return { ok: false, status: 404, json: async () => ({}) }
      }),
    )
    render(<App />)
    await userEvent.click(await screen.findByRole('button', { name: /Cart/ }))
    await userEvent.click(await screen.findByRole('button', { name: 'Continue to delivery' }))
    expect(await screen.findByLabelText('Saved address')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Continue to review' }))
    await userEvent.click(screen.getByLabelText('Pay later from My orders'))
    await userEvent.click(screen.getByRole('button', { name: 'Place order' }))
    expect(await screen.findByText('Thank you, order #5 is placed')).toBeInTheDocument()
    expect(bodies.some((b) => b.includes('"addressId":7'))).toBe(true)
  })

  it('manages addresses on the Addresses tab', async () => {
    customerSession()
    const calls: string[] = []
    const address = { id: 1, label: 'Home', line1: '1 Main St', city: 'Cairo', country: 'Egypt', isDefault: true }
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string, init?: RequestInit) => {
        calls.push(`${init?.method ?? 'GET'} ${url}`)
        if (url.startsWith('/api/addresses') && init?.method === 'POST') return { ok: true, status: 201, json: async () => address }
        if (url.startsWith('/api/addresses')) return json([address])
        if (url.startsWith('/api/cart')) return json({ lines: [], total: 0 })
        return { ok: false, status: 404, json: async () => ({}) }
      }),
    )
    render(<App />)
    await userEvent.click(await screen.findByRole('button', { name: 'Addresses' }))
    expect(await screen.findByText(/1 Main St/)).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Edit' }))
    await userEvent.clear(screen.getByLabelText('Label'))
    await userEvent.type(screen.getByLabelText('Label'), 'Office')
    await userEvent.click(screen.getByRole('button', { name: 'Update address' }))
    expect(calls).toContain('PUT /api/addresses/1')
  })

  it('lists simulated notifications on the Inbox tab', async () => {
    customerSession()
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string) => {
        if (url.startsWith('/api/notifications')) {
          return json([{ id: 1, subject: 'Welcome!', body: 'Thanks for joining.', createdAtUtc: '2026-12-01T10:00:00Z' }])
        }
        if (url.startsWith('/api/cart')) return json({ lines: [], total: 0 })
        return { ok: false, status: 404, json: async () => ({}) }
      }),
    )
    render(<App />)
    await userEvent.click(await screen.findByRole('button', { name: 'Inbox' }))
    expect(await screen.findByText('Welcome!')).toBeInTheDocument()
    expect(screen.getByText(/simulated email notifications/)).toBeInTheDocument()
  })
})
