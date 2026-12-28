import { Link, useSearchParams } from 'react-router'
import { queryStatus, usePublishScreenContext } from '../../agentic-ui/context/screenContext'
import { Badge, Button, Card, Field, inputClass, PageHeader, Pagination, QueryState, TextFilter } from '../../components/ui'
import { readFilters, withFilters } from '../../lib/filterUrl'
import { formatDate, formatMoney } from '../../lib/format'
import { orderFilterSchema, orderPaths, orderStatuses, orderStatusLabels, useOrders, type Order, type OrderFilters } from './orders'

const cancellationWindows = [
  { hours: 24, label: 'Son 24 saat' },
  { hours: 48, label: 'Son 48 saat' },
  { hours: 168, label: 'Son 7 gün' },
]

export function OrderListPage() {
  const [params, setParams] = useSearchParams()
  const filters = readFilters(orderFilterSchema, params)
  const page = Math.max(1, Number(params.get('page')) || 1)
  const query = useOrders(filters, page)

  usePublishScreenContext({
    screenId: 'orders.list',
    filters,
    ...queryStatus(query),
    recordCount: query.data?.totalCount ?? null,
  })

  const update = (changes: Partial<OrderFilters> & { page?: number }) =>
    setParams(withFilters('', { ...filters, ...changes }).slice(1))

  const hasDateRange = !!(filters.createdFrom || filters.createdTo || filters.cancelledFrom || filters.cancelledTo)

  return (
    <>
      <PageHeader title="Siparişler">
        <Button onClick={() => setParams('')}>Filtreleri temizle</Button>
      </PageHeader>
      <Card className="mb-4 p-4">
        <div className="grid grid-cols-[repeat(auto-fit,minmax(7.5rem,1fr))] gap-3">
          <TextFilter label="Sipariş numarası" value={filters.orderNumber ?? ''} onCommit={(orderNumber) => update({ orderNumber })} />
          <TextFilter label="Müşteri adı" value={filters.customerName ?? ''} onCommit={(customerName) => update({ customerName })} />
          <Field label="Sipariş durumu" active={!!filters.status}>
            <select className={inputClass} value={filters.status ?? ''} onChange={(e) => update({ status: (e.target.value || undefined) as OrderFilters['status'] })}>
              <option value="">Tümü</option>
              {orderStatuses.map((status) => (
                <option key={status} value={status}>{orderStatusLabels[status].label}</option>
              ))}
            </select>
          </Field>
          <Field label="İptal zamanı" active={!!filters.cancelledWithinHours}>
            <CancellationWindow value={filters.cancelledWithinHours} onChange={(cancelledWithinHours) => update({ cancelledWithinHours })} />
          </Field>
          <Field label="Oluşturulma günü" active={!!filters.createdOn}>
            <select className={inputClass} value={filters.createdOn ?? ''} onChange={(e) => update({ createdOn: (e.target.value || undefined) as OrderFilters['createdOn'] })}>
              <option value="">Tümü</option>
              <option value="today">Bugün</option>
            </select>
          </Field>
        </div>
        {/* Opens by itself when a date is set, so a range chosen by the agent is never hidden. */}
        <details open={hasDateRange} className="mt-3">
          <summary className="w-fit cursor-pointer rounded text-xs font-medium text-accent-700 focus-visible:outline-2 focus-visible:outline-accent-700">Tarih aralığı</summary>
          <div className="mt-3 grid grid-cols-[repeat(auto-fit,minmax(9.5rem,1fr))] gap-3">
            <DateFilter label="Oluşturulma, başlangıç" value={filters.createdFrom} onChange={(createdFrom) => update({ createdFrom })} />
            <DateFilter label="Oluşturulma, bitiş" value={filters.createdTo} onChange={(createdTo) => update({ createdTo })} />
            <DateFilter label="İptal, başlangıç" value={filters.cancelledFrom} onChange={(cancelledFrom) => update({ cancelledFrom })} />
            <DateFilter label="İptal, bitiş" value={filters.cancelledTo} onChange={(cancelledTo) => update({ cancelledTo })} />
          </div>
        </details>
      </Card>
      <Card>
        {query.data && !query.isError ? (
          <>
            <OrderTable orders={query.data.items} />
            <Pagination page={page} pageSize={query.data.pageSize} totalCount={query.data.totalCount} onChange={(next) => update({ page: next })} />
          </>
        ) : (
          <QueryState error={query.error} onRetry={() => void query.refetch()} />
        )}
      </Card>
    </>
  )
}

function DateFilter({ label, value, onChange }: { label: string; value?: string; onChange: (value?: string) => void }) {
  return (
    <Field label={label} active={!!value}>
      <input type="date" className={inputClass} value={value ?? ''} onChange={(e) => onChange(e.target.value || undefined)} />
    </Field>
  )
}

function CancellationWindow({ value, onChange }: { value?: number; onChange: (hours?: number) => void }) {
  // The agent may choose a window that is not in the list. It still has to be visible here.
  const options = cancellationWindows.some((w) => w.hours === value) || !value
    ? cancellationWindows
    : [...cancellationWindows, { hours: value, label: `Son ${value} saat` }]
  return (
    <select className={inputClass} value={value ?? ''} onChange={(e) => onChange(Number(e.target.value) || undefined)}>
      <option value="">Tümü</option>
      {options.map(({ hours, label }) => (
        <option key={hours} value={hours}>{label}</option>
      ))}
    </select>
  )
}

export function OrderTable({ orders }: { orders: Order[] }) {
  if (orders.length === 0) return <p className="p-6 text-sm text-slate-500">Bu ölçütlere uyan sipariş yok.</p>
  return (
    <div className="overflow-x-auto rounded-t-lg">
      <table className="w-full text-left text-sm">
        <thead className="border-b border-slate-200 bg-slate-50 text-xs text-slate-600">
          <tr>
            {['Sipariş', 'Müşteri', 'Durum', 'Oluşturulma', 'İptal'].map((h) => (
              <th key={h} className="px-4 py-2.5 font-medium">{h}</th>
            ))}
            <th className="px-4 py-2.5 text-right font-medium">Tutar</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-slate-100">
          {orders.map((order) => (
            <tr key={order.id} className="hover:bg-slate-50">
              <td className="px-4 py-2.5 whitespace-nowrap">
                <Link className="font-medium text-accent-700 hover:underline" to={orderPaths.detail(order.id)}>{order.orderNumber}</Link>
              </td>
              <td className="px-4 py-2.5">{order.customerName}</td>
              <td className="px-4 py-2.5"><OrderStatusBadge order={order} /></td>
              <td className="px-4 py-2.5 whitespace-nowrap text-slate-600">{formatDate(order.createdAt)}</td>
              <td className="px-4 py-2.5 whitespace-nowrap text-slate-600">{formatDate(order.cancelledAt)}</td>
              <td className="px-4 py-2.5 text-right whitespace-nowrap tabular-nums">{formatMoney(order.totalAmount, order.currency)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

export function OrderStatusBadge({ order }: { order: Order }) {
  const { label, tone } = orderStatusLabels[order.status]
  return <Badge tone={tone}>{label}</Badge>
}
