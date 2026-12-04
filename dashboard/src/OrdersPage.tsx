import { useEffect, useState } from 'react'
import { parseUtc } from './toasts'
import { api, money, ORDER_STATUSES, type Order, type OrderStatus } from './api'

export function OrdersPage() {
  const [orders, setOrders] = useState<Order[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    api.orders().then(setOrders).catch((e: Error) => setError(e.message))
  }, [])

  async function changeStatus(order: Order, status: OrderStatus) {
    setError(null)
    try {
      const updated = await api.setOrderStatus(order.id, status)
      setOrders((current) => current?.map((o) => (o.id === updated.id ? updated : o)) ?? null)
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not update the order')
    }
  }

  if (!orders) return error ? <p role="alert" className="error">{error}</p> : <p>Loading...</p>

  return (
    <div>
      {error && <p role="alert" className="error">{error}</p>}
      {orders.length === 0 ? (
        <p>No orders yet.</p>
      ) : (
        <table className="card">
          <thead>
            <tr><th>#</th><th>Date</th><th>Items</th><th>Total</th><th>Ship to</th><th>Status</th></tr>
          </thead>
          <tbody>
            {orders.map((o) => (
              <tr key={o.id}>
                <td>{o.id}</td>
                <td>{parseUtc(o.createdAtUtc).toLocaleString()}</td>
                <td>{o.items.map((i) => `${i.quantity} x ${i.productName}`).join(', ')}</td>
                <td>{money(o.total)}</td>
                <td>{o.shippingAddress}</td>
                <td>
                  <select
                    aria-label={`Status of order ${o.id}`}
                    value={o.status}
                    disabled={o.status === 'Cancelled'}
                    onChange={(e) => changeStatus(o, e.target.value as OrderStatus)}
                  >
                    {ORDER_STATUSES.map((s) => <option key={s} value={s}>{s}</option>)}
                  </select>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  )
}
