import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { api, money, type Product, type ReviewList } from './api'
import { Heart, ProductCard, useShopActions } from './ProductCard'
import { errorText, parseUtc, toast } from './toasts'
import { Stars } from './ui'

function Gallery({ product }: { product: Product }) {
  const images = api.productImages(product.id)
  const [index, setIndex] = useState(0)
  const current = Math.min(index, images.length - 1)
  return (
    <div className="gallery">
      <img className="gallery-main" src={images[current]} alt={`${product.name}, photo ${current + 1} of ${images.length}`} />
      {images.length > 1 && (
        <div className="gallery-thumbs" role="group" aria-label="Product photos">
          {images.map((src, i) => (
            <button
              key={i}
              type="button"
              className={i === current ? 'thumb active' : 'thumb'}
              aria-label={`Show photo ${i + 1}`}
              aria-pressed={i === current}
              onClick={() => setIndex(i)}
            >
              <img src={src} alt="" />
            </button>
          ))}
        </div>
      )}
    </div>
  )
}

function Reviews({ productId, onChanged }: { productId: number; onChanged: () => void }) {
  const [list, setList] = useState<ReviewList | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [rating, setRating] = useState(5)
  const [comment, setComment] = useState('')
  const [busy, setBusy] = useState(false)

  const load = useCallback(() => {
    api.reviews(productId).then(setList).catch((e: Error) => setError(e.message))
  }, [productId])
  useEffect(load, [load])

  async function submit(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await api.putReview(productId, rating, comment)
      setComment('')
      setRating(5)
      toast('Your review was saved.')
      load()
      onChanged()
    } catch (err) {
      setError(errorText(err, 'Could not save your review'))
    } finally {
      setBusy(false)
    }
  }

  async function remove() {
    setError(null)
    try {
      await api.deleteReview(productId)
      toast('Your review was deleted.')
      load()
      onChanged()
    } catch (err) {
      setError(errorText(err, 'Could not delete your review'))
    }
  }

  const mine = list?.reviews.find((r) => r.mine)
  const dist = [5, 4, 3, 2, 1].map((n) => ({ n, count: list?.reviews.filter((r) => r.rating === n).length ?? 0 }))

  return (
    <section className="card" aria-labelledby="reviews-h">
      <h2 id="reviews-h">Reviews</h2>
      {error && <p role="alert" className="error">{error}</p>}
      {!list ? (
        <p>Loading reviews...</p>
      ) : (
        <>
          {list.count > 0 && (
            <div className="rating-summary">
              <div>
                <strong className="big-rating">{list.averageRating.toFixed(1)}</strong>
                <Stars value={list.averageRating} />
                <div className="muted">{list.count} review{list.count === 1 ? '' : 's'}</div>
              </div>
              <div className="rating-bars" aria-hidden="true">
                {dist.map((d) => (
                  <div key={d.n} className="bar-row">
                    <span>{d.n}★</span>
                    <span className="bar"><span style={{ width: `${(d.count / list.count) * 100}%` }} /></span>
                    <span>{d.count}</span>
                  </div>
                ))}
              </div>
            </div>
          )}
          {list.reviews.length === 0 ? (
            <p className="muted">Be the first to review this product.</p>
          ) : (
            <ul className="reviews">
              {list.reviews.map((r) => (
                <li key={r.id} className="review">
                  <div className="row-inline">
                    <strong>{r.authorName}</strong>
                    <Stars value={r.rating} />
                    {r.verifiedPurchase && <span className="badge">Verified purchase</span>}
                  </div>
                  <p>{r.comment}</p>
                  <span className="muted">{parseUtc(r.createdAtUtc).toLocaleDateString()}</span>
                  {r.mine && (
                    <button type="button" className="secondary" onClick={remove}>Delete my review</button>
                  )}
                </li>
              ))}
            </ul>
          )}
        </>
      )}
      <form onSubmit={submit} className="review-form">
        <h3>{mine ? 'Update your review' : 'Write a review'}</h3>
        <label>
          Rating
          <select value={rating} onChange={(e) => setRating(Number(e.target.value))} aria-label="Rating">
            {[5, 4, 3, 2, 1].map((n) => (
              <option key={n} value={n}>{n} star{n === 1 ? '' : 's'}</option>
            ))}
          </select>
        </label>
        <label>
          Comment
          <textarea value={comment} onChange={(e) => setComment(e.target.value)} required maxLength={1000} rows={3} aria-label="Review comment" />
        </label>
        <button type="submit" disabled={busy}>{busy ? 'Saving...' : mine ? 'Update review' : 'Submit review'}</button>
      </form>
    </section>
  )
}

export function ProductPage({ id, onBack, onOpen, onCartChanged }: { id: number; onBack: () => void; onOpen: (id: number) => void; onCartChanged: () => void }) {
  const actions = useShopActions(onCartChanged)
  const [product, setProduct] = useState<Product | null>(null)
  const [related, setRelated] = useState<Product[]>([])
  const [error, setError] = useState<string | null>(null)
  const [quantity, setQuantity] = useState(1)

  const load = useCallback(() => {
    api.product(id).then((p) => {
      setProduct(p)
      api.shop({ category: p.category, pageSize: 5 }).then((r) => setRelated(r.items.filter((x) => x.id !== p.id).slice(0, 4))).catch(() => undefined)
    }).catch((e: Error) => setError(e.message))
  }, [id])

  useEffect(() => {
    setProduct(null)
    setQuantity(1)
    load()
    window.scrollTo?.(0, 0)
  }, [load])

  if (error) return <p role="alert" className="error">{error}</p>
  if (!product) return <p role="status">Loading product...</p>

  const max = Math.max(1, Math.min(10, product.stock))
  return (
    <div className="stack">
      <button type="button" className="link back" onClick={onBack}>← Back to shop</button>
      <div className="product-page card">
        <Gallery product={product} />
        <div className="product-info">
          <div className="muted">{product.category}</div>
          <h2 className="product-title">{product.name}</h2>
          {product.reviewCount ? (
            <p className="row-inline">
              <Stars value={product.averageRating ?? 0} />
              <span className="muted">{(product.averageRating ?? 0).toFixed(1)} ({product.reviewCount} review{product.reviewCount === 1 ? '' : 's'})</span>
            </p>
          ) : (
            <p className="muted">No reviews yet.</p>
          )}
          <p className="price-big">{money(product.price)}</p>
          <p>{product.description}</p>
          <p className={product.stock === 0 ? 'out-stock' : product.stock <= 5 ? 'low-stock' : 'in-stock'}>
            {product.stock === 0 ? 'Sold out' : product.stock <= 5 ? `Only ${product.stock} left in stock` : 'In stock'}
          </p>
          <div className="buy-row">
            <label className="row-inline">
              Quantity
              <select aria-label="Quantity" value={quantity} disabled={product.stock === 0} onChange={(e) => setQuantity(Number(e.target.value))}>
                {Array.from({ length: max }, (_, i) => i + 1).map((n) => <option key={n} value={n}>{n}</option>)}
              </select>
            </label>
            <button disabled={product.stock === 0} onClick={() => void actions.add(product, quantity)}>
              {product.stock === 0 ? 'Sold out' : 'Add to cart'}
            </button>
            <Heart active={actions.wishlist.has(product.id)} name={product.name} onToggle={() => void actions.toggleWishlist(product)} />
          </div>
          <p className="muted">Free demo shipping. Payments are simulated.</p>
        </div>
      </div>
      <Reviews productId={product.id} onChanged={load} />
      {related.length > 0 && (
        <section aria-labelledby="related-h">
          <h2 id="related-h">Related products</h2>
          <div className="grid">
            {related.map((p) => <ProductCard key={p.id} product={p} actions={actions} onOpen={onOpen} />)}
          </div>
        </section>
      )}
    </div>
  )
}
