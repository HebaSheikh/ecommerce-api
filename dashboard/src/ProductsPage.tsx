import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { api, money, type Product, type ProductInput } from './api'

const empty: ProductInput = { name: '', description: '', category: '', price: 0, stock: 0 }

export function ProductsPage() {
  const [products, setProducts] = useState<Product[]>([])
  const [editing, setEditing] = useState<Product | null>(null)
  const [form, setForm] = useState<ProductInput>(empty)
  const [error, setError] = useState<string | null>(null)

  const load = useCallback(() => {
    api.products().then((p) => setProducts(p.items)).catch((e: Error) => setError(e.message))
  }, [])

  useEffect(load, [load])

  function startEdit(product: Product | null) {
    setEditing(product)
    setForm(product ? { ...product } : empty)
  }

  async function save(e: FormEvent) {
    e.preventDefault()
    setError(null)
    try {
      const { name, description, category, price, stock } = form
      const input = { name, description, category, price: Number(price), stock: Number(stock) }
      if (editing) await api.updateProduct(editing.id, input)
      else await api.createProduct(input)
      startEdit(null)
      load()
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not save the product')
    }
  }

  async function remove(product: Product) {
    if (!window.confirm(`Delete "${product.name}"?`)) return
    setError(null)
    try {
      await api.deleteProduct(product.id)
      load()
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not delete the product')
    }
  }

  const set = <K extends keyof ProductInput>(key: K, value: ProductInput[K]) => setForm({ ...form, [key]: value })

  return (
    <div>
      {error && <p role="alert" className="error">{error}</p>}
      <form className="card product-form" onSubmit={save}>
        <h2>{editing ? `Edit product #${editing.id}` : 'Add product'}</h2>
        <label>Name<input value={form.name} onChange={(e) => set('name', e.target.value)} required /></label>
        <label>Category<input value={form.category} onChange={(e) => set('category', e.target.value)} required /></label>
        <label>Description<input value={form.description} onChange={(e) => set('description', e.target.value)} /></label>
        <label>Price<input type="number" step="0.01" min="0.01" value={form.price} onChange={(e) => set('price', Number(e.target.value))} required /></label>
        <label>Stock<input type="number" min="0" value={form.stock} onChange={(e) => set('stock', Number(e.target.value))} required /></label>
        <div className="row">
          <button type="submit">{editing ? 'Save changes' : 'Add product'}</button>
          {editing && <button type="button" className="secondary" onClick={() => startEdit(null)}>Cancel</button>}
        </div>
      </form>

      <table className="card">
        <thead>
          <tr><th>Name</th><th>Category</th><th>Price</th><th>Stock</th><th /></tr>
        </thead>
        <tbody>
          {products.map((p) => (
            <tr key={p.id}>
              <td>{p.name}</td>
              <td>{p.category}</td>
              <td>{money(p.price)}</td>
              <td className={p.stock <= 5 ? 'low' : undefined}>{p.stock}</td>
              <td className="actions">
                <button className="secondary" onClick={() => startEdit(p)}>Edit</button>
                <button className="danger" onClick={() => remove(p)}>Delete</button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
    }
