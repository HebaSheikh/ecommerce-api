import { useEffect, useState } from 'react'
import { parseUtc, registerToastSink, unregisterToastSink, type ToastItem } from './toasts'

export function ToastHost() {
  const [items, setItems] = useState<ToastItem[]>([])

  useEffect(() => {
    registerToastSink((item) => {
      setItems((cur) => [...cur, item])
      setTimeout(() => setItems((cur) => cur.filter((t) => t.id !== item.id)), 4000)
    })
    return () => unregisterToastSink()
  }, [])

  return (
    <div className="toasts" aria-live="polite" aria-atomic="false">
      {items.map((t) => (
        <div key={t.id} className={`toast ${t.kind}`} role={t.kind === 'error' ? 'alert' : 'status'}>
          {t.text}
        </div>
      ))}
    </div>
  )
}

export function Stars({ value, outOf = 5 }: { value: number; outOf?: number }) {
  const full = Math.round(value)
  return (
    <span className="stars" role="img" aria-label={`${value.toFixed(1)} out of ${outOf} stars`}>
      {Array.from({ length: outOf }, (_, i) => (
        <span key={i} aria-hidden="true" className={i < full ? 'star full' : 'star'}>
          ★
        </span>
      ))}
    </span>
  )
}

export function SkeletonCards({ count = 6 }: { count?: number }) {
  return (
    <div className="grid" aria-label="Loading" role="status">
      {Array.from({ length: count }, (_, i) => (
        <div className="card product skeleton" key={i}>
          <div className="skeleton-img" />
          <div className="skeleton-line wide" />
          <div className="skeleton-line" />
          <div className="skeleton-line short" />
        </div>
      ))}
    </div>
  )
}

export function EmptyState({ title, hint, children }: { title: string; hint?: string; children?: React.ReactNode }) {
  return (
    <div className="card empty">
      <p className="empty-title">{title}</p>
      {hint && <p className="muted">{hint}</p>}
      {children}
    </div>
  )
}

/** Countdown to a cart stock reservation expiring. */
export function HoldCountdown({ until }: { until: string }) {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    const id = setInterval(() => setNow(Date.now()), 1000)
    return () => clearInterval(id)
  }, [])
  const seconds = Math.max(0, Math.floor((parseUtc(until).getTime() - now) / 1000))
  const mm = String(Math.floor(seconds / 60)).padStart(2, '0')
  const ss = String(seconds % 60).padStart(2, '0')
  return (
    <p className={seconds > 0 ? 'hold' : 'hold expired'} role="timer">
      {seconds > 0
        ? `Your items are reserved for ${mm}:${ss}.`
        : 'Your stock reservation expired. Someone else may buy these items.'}
    </p>
  )
}
