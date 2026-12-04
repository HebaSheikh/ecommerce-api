import { useEffect, useState } from 'react'
import { api, money, type Summary } from './api'

export function SummaryPage() {
  const [summary, setSummary] = useState<Summary | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    api.summary().then(setSummary).catch((e: Error) => setError(e.message))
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
    <div className="tiles">
      {tiles.map(([label, value]) => (
        <div className="card tile" key={label}>
          <span className="tile-label">{label}</span>
          <strong className="tile-value">{value}</strong>
        </div>
      ))}
    </div>
  )
}
