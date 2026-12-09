import { useCallback, useEffect, useState } from 'react'
import { api, money, type Product } from './api'
import { errorText, toast } from './toasts'
import { Stars } from './ui'

export const CATEGORY_ICONS: Record<string, string> = {
  Accessories: '🖱️',
  Displays: '🖥️',
  Audio: '🎧',
  'Home Office': '🪑',
  Gaming: '🎮',
  Wearables: '⌚',
}
export const categoryIcon = (name: string) => CATEGORY_ICONS[name] ?? '🛍️'

export function ProductImage({ product, size }: { product: Product; size: 'card' | 'thumb' }) {
  return (
    <img
      className={size === 'card' ? 'product-img' : 'cart-thumb'}
      src={api.productImageUrl(product.id)}
      loading="lazy"
      decoding="async"
      alt={size === 'card' ? `Photo of ${product.name}` : ''}
    />
  )
}

export function Heart({ active, onToggle, name }: { active: boolean; onToggle: () => void; name: string }) {
  return (
    <button
      type="button"
      className={active ? 'heart active' : 'heart'}
      aria-pressed={active}
      aria-label={active ? `Remove ${name} from wishlist` : `Add ${name} to wishlist`}
      title={active ? 'Remove from wishlist' : 'Add to wishlist'}
      onClick={(e) => {
        e.stopPropagation()
        onToggle()
      }}
    >
      {active ? '♥' : '♡'}
    </button>
  )
}

/** Wishlist state and the add-to-cart action, shared by the home page, catalogue and product page. */
export function useShopActions(onCartChanged: () => void) {
  const [wishlist, setWishlist] = useState<Set<number>>(new Set())

  useEffect(() => {
    api
      .wishlist()
      .then((items) => setWishlist(new Set(items.map((p) => p.id))))
      .catch(() => undefined)
  }, [])

  const toggleWishlist = useCallback(
    async (p: Product) => {
      const next = new Set(wishlist)
      try {
        if (next.has(p.id)) {
          await api.wishlistRemove(p.id)
          next.delete(p.id)
          toast(`${p.name} removed from your wishlist.`)
        } else {
          await api.wishlistAdd(p.id)
          next.add(p.id)
          toast(`${p.name} saved to your wishlist.`)
        }
        setWishlist(next)
      } catch (err) {
        toast(errorText(err, 'Could not update the wishlist'), 'error')
      }
    },
    [wishlist],
  )

  const add = useCallback(
    async (p: Product, quantity = 1) => {
      try {
        await api.addToCart(p.id, quantity)
        toast(`${p.name} added to your cart.`)
        onCartChanged()
      } catch (err) {
        toast(errorText(err, 'Could not add to cart'), 'error')
      }
    },
    [onCartChanged],
  )

  return { wishlist, toggleWishlist, add }
}

export type ShopActions = ReturnType<typeof useShopActions>

export function ProductCard({ product: p, actions, onOpen }: { product: Product; actions: ShopActions; onOpen: (id: number) => void }) {
  return (
    <div
      className="card product"
      role="button"
      tabIndex={0}
      aria-label={`View details of ${p.name}`}
      onClick={() => onOpen(p.id)}
      onKeyDown={(e) => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault()
          onOpen(p.id)
        }
      }}
    >
      <div className="product-img-wrap">
        <ProductImage product={p} size="card" />
        <Heart active={actions.wishlist.has(p.id)} name={p.name} onToggle={() => void actions.toggleWishlist(p)} />
        {p.stock > 0 && p.stock <= 5 && <span className="ribbon">Only {p.stock} left</span>}
      </div>
      <div className="muted">{p.category}</div>
      <h3>{p.name}</h3>
      {p.reviewCount ? (
        <p className="row-inline">
          <Stars value={p.averageRating ?? 0} />
          <span className="muted">({p.reviewCount})</span>
        </p>
      ) : (
        <p className="muted">No reviews yet</p>
      )}
      <div className="row">
        <strong>{money(p.price)}</strong>
        <button
          disabled={p.stock === 0}
          onClick={(e) => {
            e.stopPropagation()
            void actions.add(p)
          }}
          aria-label={`Add ${p.name} to cart`}
        >
          {p.stock === 0 ? 'Sold out' : 'Add to cart'}
        </button>
      </div>
    </div>
  )
}
