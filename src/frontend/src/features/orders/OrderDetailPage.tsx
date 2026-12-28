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
      <Card className="@container">
        <div className="grid @xl:grid-cols-[1fr_16rem]">
          <Details
            items={[
              ['Müşteri', order.customerName],
              ['Durum', <OrderStatusBadge key="status" order={order} />],
              ['Oluşturulma', formatDate(order.createdAt)],
              ['İptal', formatDate(order.cancelledAt)],
            ]}
          />
          <dl className="grid grid-cols-[1fr_auto] content-start items-baseline gap-y-2 border-slate-200 p-5 text-sm tabular-nums max-@xl:border-t @xl:border-l">
            <dt className="text-slate-600">Tutar</dt>
            <dd className="text-right">{formatMoney(order.totalAmount, order.currency)}</dd>
            <dt className="text-slate-600">İndirim</dt>
            <dd className="text-right">{formatMoney(0 - order.discountAmount, order.currency)}</dd>
            <div className="col-span-2 mt-1 flex items-baseline justify-between gap-3 border-t border-slate-200 pt-3">
              <dt className="font-medium">Ödenecek</dt>
              <dd className="text-xl font-semibold tracking-tight">{formatMoney(order.totalAmount - order.discountAmount, order.currency)}</dd>
            </div>
          </dl>
        </div>
      </Card>
    </>
  )
}
