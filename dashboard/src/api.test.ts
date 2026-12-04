import { afterEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError, money, tokenStore } from './api'

function mockFetch(status: number, body: unknown) {
  const fn = vi.fn().mockResolvedValue({
    ok: status >= 200 && status < 300,
    status,
    json: async () => body,
  })
  vi.stubGlobal('fetch', fn)
  return fn
}

afterEach(() => vi.unstubAllGlobals())

describe('api client', () => {
  it('stores the token after an admin login', async () => {
    mockFetch(200, { token: 'abc', email: 'a@b.c', role: 'Admin' })
    await api.login('a@b.c', 'pw')
    expect(tokenStore.get()).toBe('abc')
  })

  it('stores the role and refresh token after a customer registers', async () => {
    mockFetch(201, { token: 'abc', email: 'a@b.c', role: 'Customer', refreshToken: 'r' })
    await api.register('A B', 'a@b.c', 'Passw0rd!')
    expect(tokenStore.getRole()).toBe('Customer')
    expect(tokenStore.getRefresh()).toBe('r')
    tokenStore.clear()
  })

  it('sends the bearer token and surfaces the problem detail on errors', async () => {
    tokenStore.set('tok')
    const fn = mockFetch(409, { detail: 'Only 2 in stock.' })
    await expect(api.summary()).rejects.toThrow('Only 2 in stock.')
    const headers = fn.mock.calls[0][1].headers as Headers
    expect(headers.get('Authorization')).toBe('Bearer tok')
  })

  it('refreshes an expired access token once and retries the request', async () => {
    tokenStore.set('old')
    tokenStore.setRefresh('r1')
    const fn = vi
      .fn()
      .mockResolvedValueOnce({ ok: false, status: 401, json: async () => ({}) })
      .mockResolvedValueOnce({ ok: true, status: 200, json: async () => ({ token: 'new', refreshToken: 'r2' }) })
      .mockResolvedValueOnce({ ok: true, status: 200, json: async () => ({ productCount: 1, orderCount: 0, revenue: 0, lowStockProducts: 0 }) })
    vi.stubGlobal('fetch', fn)
    const summary = await api.summary()
    expect(summary.productCount).toBe(1)
    expect(tokenStore.get()).toBe('new')
    expect(tokenStore.getRefresh()).toBe('r2')
    expect(fn).toHaveBeenCalledTimes(3)
    tokenStore.clear()
  })

  it('clears the session when the refresh token is rejected', async () => {
    tokenStore.set('old')
    tokenStore.setRefresh('bad')
    const fn = vi
      .fn()
      .mockResolvedValueOnce({ ok: false, status: 401, json: async () => ({}) })
      .mockResolvedValueOnce({ ok: false, status: 401, json: async () => ({}) })
    vi.stubGlobal('fetch', fn)
    await expect(api.summary()).rejects.toBeInstanceOf(ApiError)
    expect(tokenStore.get()).toBeNull()
  })

  it('formats money', () => {
    expect(money(1234.5)).toBe('$1,234.50')
  })
})
