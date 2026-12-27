import { useNavigate, useParams } from 'react-router'
import { queryStatus, usePublishScreenContext } from '../../agentic-ui/context/screenContext'
import { Button, Card, Details, PageHeader, QueryState } from '../../components/ui'
import { formatDate, formatMoney } from '../../lib/format'
import { OrderStatusBadge } from './OrderListPage'
import { orderPaths, useOrder } from './orders'

export function OrderDetailPage() {
  const { id } = useParams()
  const navigate = useNavigate()
  const query = useOrder(id)
  const order = query.isError ? undefined : query.data

  usePublishScreenContext({
    screenId: 'orders.detail',
    selectedEntity: order ? { type: 'order', id: order.id, label: order.orderNumber } : null,
    ...queryStatus(query),
  })

  if (!order) return <QueryState error={query.error} onRetry={() => void query.refetch()} />
  return (
    <>
      <PageHeader title={order.orderNumber}>
        <Button onClick={() => void navigate(orderPaths.list())}>Listeye dön</Button>
        <Button variant="primary" onClick={() => void navigate(orderPaths.edit(order.id))}>Düzenle</Button>
      </PageHeader>
      <Card>
        <Details
          items={[
            ['Müşteri', order.customerName],
            ['Durum', <OrderStatusBadge key="status" order={order} />],
            ['Oluşturulma', formatDate(order.createdAt)],
            ['İptal', formatDate(order.cancelledAt)],
            ['Tutar', formatMoney(order.totalAmount, order.currency)],
            ['İndirim', formatMoney(order.discountAmount, order.currency)],
            ['Ödenecek', formatMoney(order.totalAmount - order.discountAmount, order.currency)],
          ]}
        />
      </Card>
    </>
  )
}
