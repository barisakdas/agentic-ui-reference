import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { useNavigate, useParams } from 'react-router'
import { useFormDraft, useTrackUnsavedChanges, useUnsavedChanges } from '../../agentic-ui/context/formState'
import { queryStatus, usePublishScreenContext } from '../../agentic-ui/context/screenContext'
import { Button, Card, Field, inputClass, Notice, PageHeader, QueryState } from '../../components/ui'
import { api } from '../../lib/api'
import { formatMoney } from '../../lib/format'
import { productPaths, useProduct, type Product } from './products'

export function ProductEditPage() {
  const { id } = useParams()
  const query = useProduct(id)
  const product = query.isError ? undefined : query.data

  usePublishScreenContext({
    screenId: 'products.edit',
    selectedEntity: product ? { type: 'product', id: product.id, label: product.name } : null,
    ...queryStatus(query),
  })

  // The form mounts only with fresh data, so it never starts from a stale cached record.
  if (!product || query.isFetching) return <QueryState error={query.error} onRetry={() => void query.refetch()} />
  return <ProductForm key={product.id} product={product} />
}

function ProductForm({ product }: { product: Product }) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const initial = {
    name: product.name,
    category: product.category,
    price: String(product.price),
    stockQuantity: String(product.stockQuantity),
    isActive: product.isActive,
  }
  const [form, setForm] = useState(initial)
  const dirty = JSON.stringify(form) !== JSON.stringify(initial)
  useTrackUnsavedChanges(dirty)

  const draft = useFormDraft('product', product.id, product, (field, value) => setForm({ ...initial, [field]: String(value) }))

  // The only write path. The agent has no way to call it.
  const save = useMutation({
    mutationFn: () =>
      api.put<Product>(`/api/products/${product.id}`, { ...form, price: Number(form.price), stockQuantity: Number(form.stockQuantity) }),
    onSuccess: async () => {
      useUnsavedChanges.getState().setDirty(false)
      await navigate(productPaths.detail(product.id))
      await queryClient.invalidateQueries({ queryKey: ['products'] })
    },
  })

  const submit = (event: FormEvent) => {
    event.preventDefault()
    save.mutate()
  }

  return (
    <form onSubmit={submit}>
      <PageHeader title={`${product.name} düzenle`}>
        <Button onClick={() => void navigate(productPaths.detail(product.id))}>Vazgeç</Button>
        <Button variant="primary" type="submit" disabled={!dirty || save.isPending}>Kaydet</Button>
      </PageHeader>
      {draft && dirty && (
        <Notice tone="warning">
          AI Assistant fiyatı {formatMoney(Number(draft.from))} yerine {formatMoney(Number(draft.to))} olarak hazırladı. Değişiklik henüz
          kaydedilmedi.
        </Notice>
      )}
      {save.error && <Notice tone="danger">{save.error.message}</Notice>}
      <Card className="grid max-w-xl gap-4 p-5">
        <Field label="Ürün adı">
          <input className={inputClass} required maxLength={100} value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} />
        </Field>
        <Field label="Kategori">
          <input className={inputClass} required maxLength={100} value={form.category} onChange={(e) => setForm({ ...form, category: e.target.value })} />
        </Field>
        <Field label="Fiyat (TRY)">
          <input
            className={`${inputClass} ${draft && dirty ? 'border-amber-500! bg-amber-50!' : ''}`}
            type="number" step="0.01" required value={form.price}
            onChange={(e) => setForm({ ...form, price: e.target.value })}
          />
        </Field>
        <Field label="Stok miktarı">
          <input className={inputClass} type="number" step="1" required value={form.stockQuantity} onChange={(e) => setForm({ ...form, stockQuantity: e.target.value })} />
        </Field>
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" checked={form.isActive} onChange={(e) => setForm({ ...form, isActive: e.target.checked })} />
          Satışa açık
        </label>
      </Card>
    </form>
  )
}
