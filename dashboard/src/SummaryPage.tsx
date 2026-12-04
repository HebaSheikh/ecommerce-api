import { useEffect, useState } from 'react'
import { api, money, type Analytics, type Summary } from './api'
import { BarChart, Donut, HBars } from './Charts'

export function SummaryPage() {
  const [summary, setSummary] = useState<Summary | null>(null)
  const [analytics, setAnalytics] = useState<Analytics | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    api.summary().then(setSummary).catch((e: Error) => setError(e.message))
    api.analytics().then(setAnalytics).catch(() => undefined)
  }, [])

  if (error) return <p role="alert" className="error">{error}</p>
  if (!summary) return <p>Loading...</p>

  const tiles: [string, string][] = [
    ['Products', String(summary.productCount)],
    ['Orders', String(summary.orderCount)],
    ['Revenue (excl. cancelled)', money(summary.revenue)],
    ['Low-stock products', String(summary.lowStockProducts)],
  ]
  return (
    <div className="stack">
      <div className="tiles">
        {tiles.map(([label, value]) => (
          <div className="card tile" key={label}>
            <span className="tile-label">{label}</span>
            <strong className="tile-value">{value}</strong>
          </div>
        ))}
      </div>
      {analytics && (
        <div className="charts">
          <section className="card wide-chart" aria-labelledby="rev-h">
            <h2 id="rev-h">Revenue, last 14 days</h2>
            <BarChart
              label="Revenue per day for the last 14 days"
              data={analytics.revenueByDay.map((d) => ({ label: d.date.slice(5), value: d.revenue, sub: `${d.orders} order${d.orders === 1 ? '' : 's'}` }))}
            />
          </section>
          <section className="card" aria-labelledby="status-h">
            <h2 id="status-h">Orders by status</h2>
            <Donut label="Orders by status" data={analytics.ordersByStatus.map((s) => ({ label: s.status, value: s.count }))} />
          </section>
          <section className="card" aria-labelledby="top-h">
            <h2 id="top-h">Top products by revenue</h2>
            {analytics.topProducts.length === 0 ? (
              <p className="muted">No sales yet.</p>
            ) : (
              <HBars label="Top products by revenue" data={analytics.topProducts.map((t) => ({ label: t.name, value: t.revenue, sub: `${money(t.revenue)} · ${t.units} sold` }))} />
            )}
          </section>
        </div>
      )}
    </div>
  )
}
