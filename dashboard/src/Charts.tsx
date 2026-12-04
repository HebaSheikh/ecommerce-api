import { money } from './api'

/** Small dependency-free SVG charts for the admin dashboard. */
export function BarChart({ data, label }: { data: { label: string; value: number; sub?: string }[]; label: string }) {
  const w = 560
  const h = 190
  const pad = { l: 8, r: 8, t: 12, b: 28 }
  const max = Math.max(1, ...data.map((d) => d.value))
  const slot = (w - pad.l - pad.r) / Math.max(1, data.length)
  return (
    <svg viewBox={`0 0 ${w} ${h}`} role="img" aria-label={label} className="chart">
      <line x1={pad.l} x2={w - pad.r} y1={h - pad.b} y2={h - pad.b} className="axis" />
      {data.map((d, i) => {
        const bh = ((h - pad.t - pad.b) * d.value) / max
        const x = pad.l + i * slot + slot * 0.15
        return (
          <g key={d.label}>
            <title>{`${d.label}: ${money(d.value)}${d.sub ? ` (${d.sub})` : ''}`}</title>
            <rect x={x} y={h - pad.b - bh} width={slot * 0.7} height={Math.max(bh, d.value > 0 ? 2 : 0)} rx={3} className="bar-rect" />
            {i % 2 === 0 && (
              <text x={x + slot * 0.35} y={h - 10} textAnchor="middle" className="axis-label">
                {d.label}
              </text>
            )}
          </g>
        )
      })}
    </svg>
  )
}

const STATUS_COLORS: Record<string, string> = {
  Pending: '#f59e0b',
  Paid: '#3b82f6',
  Shipped: '#8b5cf6',
  Delivered: '#16a34a',
  Cancelled: '#ef4444',
}

export function Donut({ data, label }: { data: { label: string; value: number }[]; label: string }) {
  const total = data.reduce((s, d) => s + d.value, 0)
  const r = 54
  const c = 2 * Math.PI * r
  let offset = 0
  return (
    <div className="donut-wrap">
      <svg viewBox="0 0 140 140" role="img" aria-label={label} className="donut">
        <circle cx={70} cy={70} r={r} fill="none" className="donut-track" strokeWidth={22} />
        {total > 0 &&
          data.map((d) => {
            const len = (d.value / total) * c
            const el = (
              <circle
                key={d.label}
                cx={70}
                cy={70}
                r={r}
                fill="none"
                stroke={STATUS_COLORS[d.label] ?? '#64748b'}
                strokeWidth={22}
                strokeDasharray={`${len} ${c - len}`}
                strokeDashoffset={-offset}
                transform="rotate(-90 70 70)"
              />
            )
            offset += len
            return el
          })}
        <text x={70} y={74} textAnchor="middle" className="donut-total">{total}</text>
      </svg>
      <ul className="legend">
        {data.map((d) => (
          <li key={d.label}>
            <span className="swatch" style={{ background: STATUS_COLORS[d.label] ?? '#64748b' }} /> {d.label}: <strong>{d.value}</strong>
          </li>
        ))}
      </ul>
    </div>
  )
}

export function HBars({ data, label }: { data: { label: string; value: number; sub: string }[]; label: string }) {
  const max = Math.max(1, ...data.map((d) => d.value))
  return (
    <ul className="hbars" aria-label={label}>
      {data.map((d) => (
        <li key={d.label}>
          <span className="hbar-label">{d.label}</span>
          <span className="hbar"><span style={{ width: `${(d.value / max) * 100}%` }} /></span>
          <span className="muted">{d.sub}</span>
        </li>
      ))}
    </ul>
  )
}
