import { Link, useSearchParams } from 'react-router'
import { queryStatus, usePublishScreenContext } from '../../agentic-ui/context/screenContext'
import { Badge, Button, Card, Field, inputClass, PageHeader, Pagination, QueryState, TextFilter } from '../../components/ui'
import { readFilters, withFilters } from '../../lib/filterUrl'
import { formatMoney } from '../../lib/format'
import { productFilterSchema, productPaths, useCategories, useProducts, type Product, type ProductFilters } from './products'

const toNumber = (value: string) => (value === '' ? undefined : Number(value))

export function ProductListPage() {
  const [params, setParams] = useSearchParams()
  const filters = readFilters(productFilterSchema, params)
  const page = Math.max(1, Number(params.get('page')) || 1)
  const query = useProducts(filters, page)
  const categories = useCategories()

  usePublishScreenContext({
    screenId: 'products.list',
    filters,
    ...queryStatus(query),
    recordCount: query.data?.totalCount ?? null,
  })

  const update = (changes: Partial<ProductFilters> & { page?: number }) =>
    setParams(withFilters('', { ...filters, ...changes }).slice(1))

  return (
    <>
      <PageHeader title="Ürünler">
        <Button onClick={() => setParams('')}>Filtreleri temizle</Button>
      </PageHeader>
      <Card className="mb-4 grid grid-cols-[repeat(auto-fit,minmax(9.5rem,1fr))] gap-3 p-4">
        <TextFilter label="Ürün adı veya SKU" value={filters.name ?? ''} onCommit={(name) => update({ name })} />
        <Field label="Kategori" active={!!filters.category}>
          <select className={inputClass} value={filters.category ?? ''} onChange={(e) => update({ category: e.target.value || undefined })}>
            <option value="">Tümü</option>
            {[...new Set([...(categories.data ?? []), ...(filters.category ? [filters.category] : [])])].map((category) => (
              <option key={category}>{category}</option>
            ))}
          </select>
        </Field>
        <Field label="Satış durumu" active={filters.isActive !== undefined}>
          <select
            className={inputClass}
            value={filters.isActive === undefined ? '' : String(filters.isActive)}
            onChange={(e) => update({ isActive: e.target.value === '' ? undefined : e.target.value === 'true' })}
          >
            <option value="">Tümü</option>
            <option value="true">Aktif</option>
            <option value="false">Pasif</option>
          </select>
        </Field>
        <Field label="Stok durumu" active={!!filters.stockStatus}>
          <select className={inputClass} value={filters.stockStatus ?? ''} onChange={(e) => update({ stockStatus: (e.target.value || undefined) as ProductFilters['stockStatus'] })}>
            <option value="">Tümü</option>
            <option value="inStock">Stokta var</option>
            <option value="outOfStock">Stokta yok</option>
          </select>
        </Field>
        <TextFilter label="En düşük fiyat" type="number" value={String(filters.minPrice ?? '')} onCommit={(value) => update({ minPrice: toNumber(value) })} />
        <TextFilter label="En yüksek fiyat" type="number" value={String(filters.maxPrice ?? '')} onCommit={(value) => update({ maxPrice: toNumber(value) })} />
      </Card>
      <Card>
        {query.data && !query.isError ? (
          <>
            <ProductTable products={query.data.items} />
            <Pagination page={page} pageSize={query.data.pageSize} totalCount={query.data.totalCount} onChange={(next) => update({ page: next })} />
          </>
        ) : (
          <QueryState error={query.error} onRetry={() => void query.refetch()} />
        )}
      </Card>
    </>
  )
}

function ProductTable({ products }: { products: Product[] }) {
  if (products.length === 0) return <p className="p-6 text-sm text-slate-500">Bu ölçütlere uyan ürün yok.</p>
  return (
    <div className="overflow-x-auto rounded-t-lg">
      <table className="w-full text-left text-sm">
        <thead className="border-b border-slate-200 bg-slate-50 text-xs text-slate-600">
          <tr>
            {['Ürün', 'SKU', 'Kategori', 'Durum'].map((h) => (
              <th key={h} className="px-4 py-2.5 font-medium">{h}</th>
            ))}
            <th className="px-4 py-2.5 text-right font-medium">Stok</th>
            <th className="px-4 py-2.5 text-right font-medium">Fiyat</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-slate-100">
          {products.map((product) => (
            <tr key={product.id} className="hover:bg-slate-50">
              <td className="px-4 py-2.5">
                <Link className="font-medium text-accent-700 hover:underline" to={productPaths.detail(product.id)}>{product.name}</Link>
              </td>
              <td className="px-4 py-2.5 whitespace-nowrap text-slate-600">{product.sku}</td>
              <td className="px-4 py-2.5">{product.category}</td>
              <td className="px-4 py-2.5"><ActiveBadge active={product.isActive} /></td>
              <td className={`px-4 py-2.5 text-right tabular-nums ${product.stockQuantity === 0 ? 'font-medium text-red-700' : ''}`}>{product.stockQuantity}</td>
              <td className="px-4 py-2.5 text-right whitespace-nowrap tabular-nums">{formatMoney(product.price)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

export function ActiveBadge({ active }: { active: boolean }) {
  return <Badge tone={active ? 'success' : 'neutral'}>{active ? 'Aktif' : 'Pasif'}</Badge>
}
