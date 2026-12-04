import { useEffect, useState } from 'react'
import { api, type Category, type Product, type Sort } from './api'
import { categoryIcon, ProductCard, useShopActions } from './ProductCard'
import { SkeletonCards } from './ui'

export type ShopPreset = { category?: string; sort?: Sort; search?: string; key: number }

const SLIDES = [
  { id: 'audio', title: 'Sound that moves with you', text: 'Headphones, speakers and earbuds for work and play.', cta: 'Shop audio', preset: { category: 'Audio' }, className: 'slide-a' },
  { id: 'coupon', title: 'Welcome offer: 10% off', text: 'Use code WELCOME10 at checkout. Try TECH15 or SAVE20 too.', cta: 'Start shopping', preset: {}, className: 'slide-b' },
  { id: 'office', title: 'Set up your desk', text: 'Chairs, lamps and stands for a better work day.', cta: 'Shop home office', preset: { category: 'Home Office' }, className: 'slide-c' },
] as const

function HeroBanner({ onShop }: { onShop: (p: Omit<ShopPreset, 'key'>) => void }) {
  const [index, setIndex] = useState(0)
  const [paused, setPaused] = useState(false)
  useEffect(() => {
    if (paused) return
    const id = setInterval(() => setIndex((i) => (i + 1) % SLIDES.length), 5000)
    return () => clearInterval(id)
  }, [paused])
  const slide = SLIDES[index]
  return (
    <section
      className={`hero ${slide.className}`}
      aria-roledescription="carousel"
      aria-label="Promotions"
      onMouseEnter={() => setPaused(true)}
      onMouseLeave={() => setPaused(false)}
    >
      <div className="hero-text" aria-live="polite">
        <h2>{slide.title}</h2>
        <p>{slide.text}</p>
        <button type="button" onClick={() => onShop(slide.preset)}>
          {slide.cta}
        </button>
      </div>
      <div className="hero-dots">
        {SLIDES.map((s, i) => (
          <button
            key={s.id}
            type="button"
            className={i === index ? 'dot active' : 'dot'}
            aria-label={`Show promotion ${i + 1}: ${s.title}`}
            aria-current={i === index}
            onClick={() => setIndex(i)}
          />
        ))}
      </div>
    </section>
  )
}

export function HomePage({
  onShop,
  onOpen,
  onCartChanged,
}: {
  onShop: (p: Omit<ShopPreset, 'key'>) => void
  onOpen: (id: number) => void
  onCartChanged: () => void
}) {
  const actions = useShopActions(onCartChanged)
  const [categories, setCategories] = useState<Category[] | null>(null)
  const [best, setBest] = useState<Product[] | null>(null)
  const [fresh, setFresh] = useState<Product[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    api.categories().then(setCategories).catch((e: Error) => setError(e.message))
    api.shop({ sort: 'rating', pageSize: 4, minRating: 1 }).then((p) => setBest(p.items)).catch((e: Error) => setError(e.message))
    api.shop({ sort: 'newest', pageSize: 4 }).then((p) => setFresh(p.items)).catch((e: Error) => setError(e.message))
  }, [])

  return (
    <div className="stack">
      <HeroBanner onShop={onShop} />
      {error && <p role="alert" className="error">{error}</p>}
      <section aria-labelledby="cats">
        <h2 id="cats">Shop by category</h2>
        <div className="cat-tiles">
          {(categories ?? []).map((c) => (
            <button key={c.name} type="button" className="card cat-tile" onClick={() => onShop({ category: c.name })}>
              <span className="cat-icon" aria-hidden="true">{categoryIcon(c.name)}</span>
              <strong>{c.name}</strong>
              <span className="muted">{c.count} product{c.count === 1 ? '' : 's'}</span>
            </button>
          ))}
        </div>
      </section>
      <section aria-labelledby="best">
        <div className="row">
          <h2 id="best">Best rated</h2>
          <button type="button" className="link" onClick={() => onShop({ sort: 'rating' })}>See all</button>
        </div>
        {best ? <div className="grid">{best.map((p) => <ProductCard key={p.id} product={p} actions={actions} onOpen={onOpen} />)}</div> : <SkeletonCards count={4} />}
      </section>
      <section aria-labelledby="new">
        <div className="row">
          <h2 id="new">New arrivals</h2>
          <button type="button" className="link" onClick={() => onShop({ sort: 'newest' })}>See all</button>
        </div>
        {fresh ? <div className="grid">{fresh.map((p) => <ProductCard key={p.id} product={p} actions={actions} onOpen={onOpen} />)}</div> : <SkeletonCards count={4} />}
      </section>
    </div>
  )
}
