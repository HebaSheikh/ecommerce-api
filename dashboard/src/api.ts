export type Product = {
  id: number
  name: string
  description: string
  category: string
  price: number
  stock: number
}

export type ProductInput = Omit<Product, 'id'>

export type OrderItem = { productId: number; productName: string; unitPrice: number; quantity: number }

export const ORDER_STATUSES = ['Pending', 'Paid', 'Shipped', 'Delivered', 'Cancelled'] as const
export type OrderStatus = (typeof ORDER_STATUSES)[number]

export type Order = {
  id: number
  createdAtUtc: string
  status: OrderStatus
  total: number
  shippingAddress: string
  items: OrderItem[]
}

export type Summary = { productCount: number; orderCount: number; revenue: number; lowStockProducts: number }

export type Paged<T> = { items: T[]; page: number; pageSize: number; totalCount: number }

export class ApiError extends Error {
  status: number
  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

const TOKEN_KEY = 'ecommerce.token'
const REFRESH_KEY = 'ecommerce.refreshToken'

export const tokenStore = {
  get: () => localStorage.getItem(TOKEN_KEY),
  set: (token: string) => localStorage.setItem(TOKEN_KEY, token),
  getRefresh: () => localStorage.getItem(REFRESH_KEY),
  setRefresh: (token: string) => localStorage.setItem(REFRESH_KEY, token),
  clear: () => {
    localStorage.removeItem(TOKEN_KEY)
    localStorage.removeItem(REFRESH_KEY)
  },
}

/** Access tokens are short-lived. On a 401 we trade the refresh token for a new pair once and retry. */
async function refreshSession(): Promise<boolean> {
  const refreshToken = tokenStore.getRefresh()
  if (!refreshToken) return false
  const response = await fetch('/api/auth/refresh', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ refreshToken }),
  })
  if (!response.ok) {
    tokenStore.clear()
    return false
  }
  const result = (await response.json()) as { token: string; refreshToken: string }
  tokenStore.set(result.token)
  tokenStore.setRefresh(result.refreshToken)
  return true
}

async function request<T>(path: string, init: RequestInit = {}, retried = false): Promise<T> {
  const headers = new Headers(init.headers)
  if (init.body) headers.set('Content-Type', 'application/json')
  const token = tokenStore.get()
  if (token) headers.set('Authorization', `Bearer ${token}`)

  const response = await fetch(path, { ...init, headers })
  if (response.status === 401 && token && !retried && (await refreshSession())) {
    return request<T>(path, init, true)
  }
  if (!response.ok) {
    let message = `Request failed (${response.status})`
    try {
      const problem = await response.json()
      message = problem.detail ?? problem.title ?? message
    } catch {
      /* body was not JSON */
    }
    throw new ApiError(response.status, message)
  }
  return response.status === 204 ? (undefined as T) : ((await response.json()) as T)
}

export const api = {
  async login(email: string, password: string) {
    const result = await request<{ token: string; email: string; role: string; refreshToken?: string }>('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password }),
    })
    if (result.role !== 'Admin') throw new ApiError(403, 'This dashboard is for admin accounts only.')
    tokenStore.set(result.token)
    if (result.refreshToken) tokenStore.setRefresh(result.refreshToken)
    return result
  },
  logout: () => {
    const refreshToken = tokenStore.getRefresh()
    tokenStore.clear()
    if (refreshToken) {
      void fetch('/api/auth/logout', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken }),
      }).catch(() => undefined)
    }
  },
  summary: () => request<Summary>('/api/admin/summary'),
  products: (page = 1, pageSize = 50) => request<Paged<Product>>(`/api/products?page=${page}&pageSize=${pageSize}`),
  createProduct: (input: ProductInput) =>
    request<Product>('/api/products', { method: 'POST', body: JSON.stringify(input) }),
  updateProduct: (id: number, input: ProductInput) =>
    request<Product>(`/api/products/${id}`, { method: 'PUT', body: JSON.stringify(input) }),
  deleteProduct: (id: number) => request<void>(`/api/products/${id}`, { method: 'DELETE' }),
  orders: () => request<Order[]>('/api/admin/orders'),
  setOrderStatus: (id: number, status: OrderStatus) =>
    request<Order>(`/api/admin/orders/${id}/status`, { method: 'PUT', body: JSON.stringify({ status }) }),
}

export const money = (value: number) =>
  new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(value)
