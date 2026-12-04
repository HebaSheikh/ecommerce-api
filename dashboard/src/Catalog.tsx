import { useEffect, useState, type FormEvent } from 'react'
import { api, SORTS, type Category, type Product, type ShopQuery, type Sort } from './api'
import type { ShopPreset } from './Home'
import { categoryIcon, ProductCard, useShopActions } from './ProductCard'
import { EmptyState, SkeletonCards } from './ui'

const PAGE_SIZE = 8

function Pagination({ page, pages, onPage }: { page: number; pages: number; onPage: (p: number) => void }) {
  if (pages <= 1) return null
  return (
    <nav className="pagination" aria-label="Pagination">
      <button type="button" className="secondary" disabled={page <= 1} onClick={() => onPage(page - 1)}>
        Previous
      </button>
      {Array.from({ length: pages }, (_, i) => i + 1).map((n) => (
        <button
          key={n}
          type="button"
          className={n === page ? 'page active' : 'page secondary'}
          aria-label={`Page ${n}`}
          aria-current={n === page ? 'page' : undefined}
          onClick={() => onPage(n)}
        >
          {n}
        </button>
      ))}
      <button type="button" className="secondary" disabled={page >= pages} onClick={() => onPage(page + 1)}>
        Next
      </button>
    </nav>
  )
}

export function ShopPage({ preset, onOpen, onCartChanged }: { preset?: ShopPreset; onOpen: (id: number) => void; onCartChanged: () => void }) {
  const actions = useShopActions(onCartChanged)
  const [categories, setCategories] = useState<Category[]>([])
  const [query, setQuery] = useState<ShopQuery>({ category: preset?.category, sort: preset?.sort ?? 'name', search: preset?.search, page: 1 })
  const [searchText, setSearchText] = useState(preset?.search ?? '')
  const [minText, setMinText] = useState('')
  const [maxText, setMaxText] = useState('')
  const [result, setResult] = useState<{ items: Product[]; total: number } | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    api.categories().then(setCategories).catch(() => undefined)
  }, [])

  useEffect(() => {
    let live = true
    api
      .shop({ ...query, pageSize: PAGE_SIZE })
      .then((p) => {
        if (!live) return
        setError(null)
        setResult({ items: p.items, total: p.totalCount })
      })
      .catch((e: Error) => live && setError(e.message))
    return () => {
      live = false
    }
  }, [query])

  const change = (patch: Partial<ShopQuery>) => setQuery((q) => ({ ...q, ...patch, page: patch.page ?? 1 }))

  function applyPrice(e: FormEvent) {
    e.preventDefault()
    change({ minPrice: minText === '' ? undefined : Number(minText), maxPrice: maxText === '' ? undefined : Number(maxText) })
  }

  function clearAll() {
    setSearchText('')
    setMinText('')
    setMaxText('')
    setQuery({ sort: 'name', page: 1 })
  }

  const chips: [string, () => void][] = []
  if (query.category) chips.push([`Category: ${query.category}`, () => change({ category: undefined })])
  if (query.minRating) chips.push([`${query.minRating}+ stars`, () => change({ minRating: undefined })])
  if (query.minPrice !== undefined || query.maxPrice !== undefined)
    chips.push([`Price: ${query.minPrice ?? 0} to ${query.maxPrice ?? 'any'}`, () => { setMinText(''); setMaxText(''); change({ minPrice: undefined, maxPrice: undefined }) }])
  if (query.search) chips.push([`Search: ${query.search}`, () => { setSearchText(''); change({ search: undefined }) }])

  const pages = result ? Math.max(1, Math.ceil(result.total / PAGE_SIZE)) : 1

  return (
    <div className="catalog">
      <aside className="filters card" aria-label="Filters">
        <h2>Filters</h2>
        <fieldset>
          <legend>Category</legend>
          <label className="row-inline">
            <input type="radio" name="category" checked={!query.category} onChange={() => change({ category: undefined })} />
            All categories
          </label>
          {categories.map((c) => (
            <label key={c.name} className="row-inline">
              <input type="radio" name="category" checked={query.category === c.name} onChange={() => change({ category: c.name })} />
              {categoryIcon(c.name)} {c.name} <span className="muted">({c.count})</span>
            </label>
          ))}
        </fieldset>
        <form onSubmit={applyPrice}>
          <fieldset>
            <legend>Price (USD)</legend>
            <div className="price-range">
              <input type="number" min={0} placeholder="Min" aria-label="Minimum price" value={minText} onChange={(e) => setMinText(e.target.value)} />
              <input type="number" min={0} placeholder="Max" aria-label="Maximum price" value={maxText} onChange={(e) => setMaxText(e.target.value)} />
            </div>
            <button type="submit" className="secondary">Apply</button>
          </fieldset>
        </form>
        <fieldset>
          <legend>Customer rating</legend>
          {[0, 4, 3].map((r) => (
            <label key={r} className="row-inline">
              <input type="radio" name="rating" checked={(query.minRating ?? 0) === r} onChange={() => change({ minRating: r || undefined })} />
              {r === 0 ? 'Any rating' : `${r} stars & up`}
            </label>
          ))}
        </fieldset>
      </aside>

      <div>
        <form
          className="toolbar"
          role="search"
          onSubmit={(e: FormEvent) => {
            e.preventDefault()
            change({ search: searchText.trim() || undefined })
          }}
        >
          <input aria-label="Search products" placeholder="Search products" value={searchText} onChange={(e) => setSearchText(e.target.value)} />
          <button type="submit" className="secondary">Search</button>
          <select aria-label="Sort by" value={query.sort ?? 'name'} onChange={(e) => change({ sort: e.target.value as Sort })}>
            {SORTS.map(([value, label]) => (
              <option key={value} value={value}>{label}</option>
            ))}
          </select>
        </form>
        {chips.length > 0 && (
          <div className="chips">
            {chips.map(([label, remove]) => (
              <button key={label} type="button" className="chip" onClick={remove} aria-label={`Remove filter ${label}`}>
                {label} ×
              </button>
            ))}
            <button type="button" className="link" onClick={clearAll}>Clear all</button>
          </div>
        )}
        {error && <p role="alert" className="error">{error}</p>}
        {!result ? (
          <SkeletonCards />
        ) : result.items.length === 0 ? (
          <EmptyState title="No products match these filters" hint="Try removing a filter or searching for something else.">
            <button type="button" className="secondary" onClick={clearAll}>Clear filters</button>
          </EmptyState>
        ) : (
          <>
            <p className="muted" role="status">{result.total} product{result.total === 1 ? '' : 's'}</p>
            <div className="grid">
              {result.items.map((p) => (
                <ProductCard key={p.id} product={p} actions={actions} onOpen={onOpen} />
              ))}
            </div>
            <Pagination page={query.page ?? 1} pages={pages} onPage={(n) => change({ page: n })} />
          </>
        )}
      </div>
    </div>
  )
}
