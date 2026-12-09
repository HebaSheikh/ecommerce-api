import { afterEach, vi, describe, expect, it } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import App from './App'
import { BarChart, Donut } from './Charts'
import { tokenStore } from './api'

afterEach(() => {
  vi.unstubAllGlobals()
  tokenStore.clear()
})

describe('theme and charts', () => {
  it('starts in dark mode, toggles to light and remembers it', async () => {
    tokenStore.set('t')
    tokenStore.setRole('Customer')
    vi.stubGlobal('fetch', vi.fn(async (url: string) => ({ ok: true, status: 200, json: async () => (url.includes('categories') ? [] : { items: [], lines: [], total: 0, page: 1, pageSize: 8, totalCount: 0 }) })))
    render(<App />)
    expect(document.documentElement.dataset.theme).toBe('dark')
    await userEvent.click(screen.getByRole('button', { name: 'Light mode' }))
    expect(document.documentElement.dataset.theme).toBe('light')
    expect(localStorage.getItem('ecommerce.theme')).toBe('light')
    await userEvent.click(screen.getByRole('button', { name: 'Dark mode' }))
    expect(document.documentElement.dataset.theme).toBe('dark')
  })

  it('keeps a saved theme over the dark default', () => {
    localStorage.setItem('ecommerce.theme', 'light')
    tokenStore.set('t')
    tokenStore.setRole('Customer')
    vi.stubGlobal('fetch', vi.fn(async (url: string) => ({ ok: true, status: 200, json: async () => (url.includes('categories') ? [] : { items: [], lines: [], total: 0, page: 1, pageSize: 8, totalCount: 0 }) })))
    render(<App />)
    expect(document.documentElement.dataset.theme).toBe('light')
  })

  it('renders chart components', () => {
    const { container } = render(
      <div>
        <BarChart label="Sales" data={[{ label: 'Mon', value: 3 }, { label: 'Tue', value: 5 }]} />
        <Donut label="Status" data={[{ label: 'Paid', value: 2 }, { label: 'Pending', value: 1 }]} />
      </div>,
    )
    expect(container.querySelectorAll('svg').length).toBeGreaterThanOrEqual(2)
  })
})
