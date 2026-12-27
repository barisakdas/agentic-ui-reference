import { useNavigate, useParams } from 'react-router'
import { queryStatus, usePublishScreenContext } from '../../agentic-ui/context/screenContext'
import { Button, Card, Details, PageHeader, QueryState } from '../../components/ui'
import { formatDate, formatMoney } from '../../lib/format'
import { ActiveBadge } from './ProductListPage'
import { productPaths, useProduct } from './products'

export function ProductDetailPage() {
  const { id } = useParams()
  const navigate = useNavigate()
  const query = useProduct(id)
  const product = query.isError ? undefined : query.data

  usePublishScreenContext({
    screenId: 'products.detail',
    selectedEntity: product ? { type: 'product', id: product.id, label: product.name } : null,
    ...queryStatus(query),
  })

  if (!product) return <QueryState error={query.error} onRetry={() => void query.refetch()} />
  return (
    <>
      <PageHeader title={product.name}>
        <Button onClick={() => void navigate(productPaths.list())}>Listeye dön</Button>
        <Button variant="primary" onClick={() => void navigate(productPaths.edit(product.id))}>Düzenle</Button>
      </PageHeader>
      <Card>
        <Details
          items={[
            ['SKU', product.sku],
            ['Kategori', product.category],
            ['Durum', <ActiveBadge key="active" active={product.isActive} />],
            ['Stok', product.stockQuantity],
            ['Fiyat', formatMoney(product.price)],
            ['Oluşturulma', formatDate(product.createdAt)],
          ]}
        />
      </Card>
    </>
  )
}
