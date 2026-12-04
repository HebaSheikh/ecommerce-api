export type Product = {
  id: number
  name: string
  description: string
  category: string
  price: number
  stock: number
  averageRating?: number
  reviewCount?: number
}

export type ProductInput = Omit<Product, 'id' | 'averageRating' | 'reviewCount'>

export type Category = { name: string; count: number }
export const SORTS = [
  ['name', 'Name A-Z'],
  ['price_asc', 'Price: low to high'],
  ['price_desc', 'Price: high to low'],
  ['rating', 'Best rated'],
  ['newest', 'Newest'],
] as const
export type Sort = (typeof SORTS)[number][0]
export type ShopQuery = {
  search?: string
  category?: string
  minPrice?: number
  maxPrice?: number
  minRating?: number
  sort?: Sort
  page?: number
  pageSize?: number
}

export type TrackingStep = { step: string; reached: boolean; atUtc?: string | null }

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
  paymentReference?: string | null
  subtotal?: number
  discount?: number
  timeline?: TrackingStep[]
}

export type CartLine = { productId: number; name: string; unitPrice: number; quantity: number; lineTotal: number }
export type Cart = { lines: CartLine[]; total: number; reservedUntilUtc?: string | null; discount?: number; couponCode?: string | null }
export type Analytics = {
  revenueByDay: { date: string; revenue: number; orders: number }[]
  topProducts: { name: string; units: number; revenue: number }[]
  ordersByStatus: { status: string; count: number }[]
}

export type Review = {
  id: number
  productId: number
  authorName: string
  rating: number
  comment: string
  createdAtUtc: string
  verifiedPurchase: boolean
  mine: boolean
}
export type ReviewList = { reviews: Review[]; averageRating: number; count: number }
export type Address = { id: number; label: string; line1: string; city: string; country: string; isDefault: boolean }
export type AddressInput = Omit<Address, 'id'>
export type AppNotification = { id: number; subject: string; body: string; createdAtUtc: string }
export type Role = 'Admin' | 'Customer'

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
const ROLE_KEY = 'ecommerce.role'

export const tokenStore = {
  get: () => localStorage.getItem(TOKEN_KEY),
  set: (token: string) => localStorage.setItem(TOKEN_KEY, token),
  getRole: (): Role | null => localStorage.getItem(ROLE_KEY) as Role | null,
  setRole: (role: string) => localStorage.setItem(ROLE_KEY, role),
  getRefresh: () => localStorage.getItem(REFRESH_KEY),
  setRefresh: (token: string) => localStorage.setItem(REFRESH_KEY, token),
  clear: () => {
    localStorage.removeItem(TOKEN_KEY)
    localStorage.removeItem(REFRESH_KEY)
    localStorage.removeItem(ROLE_KEY)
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

type AuthResult = { token: string; email: string; role: string; refreshToken?: string }

function storeSession(result: AuthResult) {
  tokenStore.set(result.token)
  tokenStore.setRole(result.role)
  if (result.refreshToken) tokenStore.setRefresh(result.refreshToken)
  return result
}

export const api = {
  async login(email: string, password: string) {
    return storeSession(
      await request<AuthResult>('/api/auth/login', { method: 'POST', body: JSON.stringify({ email, password }) }),
    )
  },
  async register(fullName: string, email: string, password: string) {
    return storeSession(
      await request<AuthResult>('/api/auth/register', {
        method: 'POST',
        body: JSON.stringify({ fullName, email, password }),
      }),
    )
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
  shop: (q: ShopQuery = {}) => {
    const params = new URLSearchParams()
    params.set('pageSize', String(q.pageSize ?? 12))
    params.set('page', String(q.page ?? 1))
    if (q.search) params.set('search', q.search)
    if (q.category) params.set('category', q.category)
    if (q.minPrice !== undefined) params.set('minPrice', String(q.minPrice))
    if (q.maxPrice !== undefined) params.set('maxPrice', String(q.maxPrice))
    if (q.minRating) params.set('minRating', String(q.minRating))
    if (q.sort && q.sort !== 'name') params.set('sort', q.sort)
    return request<Paged<Product>>(`/api/products?${params}`)
  },
  categories: () => request<Category[]>('/api/products/categories'),
  product: (id: number) => request<Product>(`/api/products/${id}`),
  quote: (couponCode: string) =>
    request<Cart>('/api/cart/quote', { method: 'POST', body: JSON.stringify({ couponCode }) }),
  analytics: () => request<Analytics>('/api/admin/analytics'),
  cart: () => request<Cart>('/api/cart'),
  addToCart: (productId: number, quantity = 1) =>
    request<Cart>('/api/cart/items', { method: 'POST', body: JSON.stringify({ productId, quantity }) }),
  setCartQuantity: (productId: number, quantity: number) =>
    request<Cart>(`/api/cart/items/${productId}`, { method: 'PUT', body: JSON.stringify({ quantity }) }),
  removeFromCart: (productId: number) => request<Cart>(`/api/cart/items/${productId}`, { method: 'DELETE' }),
  checkout: (shippingAddress?: string, addressId?: number, couponCode?: string) =>
    request<Order>('/api/orders/checkout', {
      method: 'POST',
      body: JSON.stringify({ shippingAddress, addressId, couponCode: couponCode || undefined }),
    }),
  myOrders: () => request<Order[]>('/api/orders'),
  pay: (orderId: number, paymentToken: string) =>
    request<Order>(`/api/orders/${orderId}/pay`, { method: 'POST', body: JSON.stringify({ paymentToken }) }),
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
  productImageUrl: (productId: number) => `/api/products/${productId}/image`,
  /** All images of a product. The API serves one image per product; the demo build overrides this with a gallery. */
  productImages: (productId: number): string[] => [`/api/products/${productId}/image`],
  reviews: (productId: number) => request<ReviewList>(`/api/products/${productId}/reviews`),
  putReview: (productId: number, rating: number, comment: string) =>
    request<Review>(`/api/products/${productId}/reviews`, { method: 'PUT', body: JSON.stringify({ rating, comment }) }),
  deleteReview: (productId: number) => request<void>(`/api/products/${productId}/reviews`, { method: 'DELETE' }),
  wishlist: () => request<Product[]>('/api/wishlist'),
  wishlistAdd: (productId: number) => request<void>(`/api/wishlist/${productId}`, { method: 'PUT' }),
  wishlistRemove: (productId: number) => request<void>(`/api/wishlist/${productId}`, { method: 'DELETE' }),
  addresses: () => request<Address[]>('/api/addresses'),
  createAddress: (input: AddressInput) =>
    request<Address>('/api/addresses', { method: 'POST', body: JSON.stringify(input) }),
  updateAddress: (id: number, input: AddressInput) =>
    request<Address>(`/api/addresses/${id}`, { method: 'PUT', body: JSON.stringify(input) }),
  deleteAddress: (id: number) => request<void>(`/api/addresses/${id}`, { method: 'DELETE' }),
  notifications: () => request<AppNotification[]>('/api/notifications'),
}

export const money = (value: number) =>
  new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(value)
