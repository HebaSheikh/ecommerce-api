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

  it('rejects customer accounts and keeps no token', async () => {
    mockFetch(200, { token: 'abc', email: 'a@b.c', role: 'Customer' })
    await expect(api.login('a@b.c', 'pw')).rejects.toBeInstanceOf(ApiError)
    expect(tokenStore.get()).toBeNull()
  })

  it('sends the bearer token and surfaces the problem detail on errors', async () => {
    tokenStore.set('tok')
    const fn = mockFetch(409, { detail: 'Only 2 in stock.' })
    await expect(api.summary()).rejects.toThrow('Only 2 in stock.')
    const headers = fn.mock.calls[0][1].headers as Headers
    expect(headers.get('Authorization')).toBe('Bearer tok')
  })

  it('formats money', () => {
    expect(money(1234.5)).toBe('$1,234.50')
  })
})
