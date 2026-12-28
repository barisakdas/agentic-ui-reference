import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { useNavigate, useParams } from 'react-router'
import { useFormDraft, useTrackUnsavedChanges, useUnsavedChanges } from '../../agentic-ui/context/formState'
import { queryStatus, usePublishScreenContext } from '../../agentic-ui/context/screenContext'
import { Button, Card, Field, inputClass, Notice, PageHeader, QueryState } from '../../components/ui'
import { api } from '../../lib/api'
import { formatMoney } from '../../lib/format'
import { orderPaths, orderStatuses, orderStatusLabels, useOrder, type Order, type OrderStatus } from './orders'

export function OrderEditPage() {
  const { id } = useParams()
  const query = useOrder(id)
  const order = query.isError ? undefined : query.data

  usePublishScreenContext({
    screenId: 'orders.edit',
    selectedEntity: order ? { type: 'order', id: order.id, label: order.orderNumber } : null,
    ...queryStatus(query),
  })

  // The form mounts only with fresh data, so it never starts from a stale cached record.
  if (!order || query.isFetching) return <QueryState error={query.error} onRetry={() => void query.refetch()} />
  return <OrderForm key={order.id} order={order} />
}

function OrderForm({ order }: { order: Order }) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const initial = { customerName: order.customerName, status: order.status, discountAmount: String(order.discountAmount) }
  const [form, setForm] = useState(initial)
  const dirty = JSON.stringify(form) !== JSON.stringify(initial)
  useTrackUnsavedChanges(dirty)

  const draft = useFormDraft('order', order.id, order, (field, value) => setForm({ ...initial, [field]: String(value) }))

  // The only write path. The agent has no way to call it.
  const save = useMutation({
    mutationFn: () => api.put<Order>(`/api/orders/${order.id}`, { ...form, discountAmount: Number(form.discountAmount) }),
    onSuccess: async () => {
      useUnsavedChanges.getState().setDirty(false)
      await navigate(orderPaths.detail(order.id))
      await queryClient.invalidateQueries({ queryKey: ['orders'] })
    },
  })

  const submit = (event: FormEvent) => {
    event.preventDefault()
    save.mutate()
  }

  return (
    <form onSubmit={submit}>
      <PageHeader title={`${order.orderNumber} düzenle`}>
        <Button onClick={() => void navigate(orderPaths.detail(order.id))}>Vazgeç</Button>
        <Button variant="primary" type="submit" disabled={!dirty || save.isPending}>Kaydet</Button>
      </PageHeader>
      {draft && dirty && (
        <Notice tone="warning">
          AI Assistant indirimi {formatMoney(Number(draft.from), order.currency)} yerine {formatMoney(Number(draft.to), order.currency)} olarak
          hazırladı. Değişiklik henüz kaydedilmedi.
        </Notice>
      )}
      {save.error && <Notice tone="danger">{save.error.message}</Notice>}
      <Card className="grid max-w-xl gap-4 p-5">
        <Field label="Müşteri adı">
          <input className={inputClass} required maxLength={100} value={form.customerName} onChange={(e) => setForm({ ...form, customerName: e.target.value })} />
        </Field>
        <Field label="Durum">
          <select className={inputClass} disabled={order.isClosed} value={form.status} onChange={(e) => setForm({ ...form, status: e.target.value as OrderStatus })}>
            {orderStatuses.map((status) => (
              <option key={status} value={status}>{orderStatusLabels[status].label}</option>
            ))}
          </select>
        </Field>
        <Field label={`İndirim (${order.currency})`}>
          <input
            className={`${inputClass} ${draft && dirty ? 'border-amber-500! bg-amber-50!' : ''}`}
            type="number" step="0.01" required disabled={order.isClosed}
            value={form.discountAmount}
            onChange={(e) => setForm({ ...form, discountAmount: e.target.value })}
          />
        </Field>
        <p className="text-sm text-slate-600">
          Tutar {formatMoney(order.totalAmount, order.currency)}, ödenecek{' '}
          <strong className="font-semibold text-slate-900">{formatMoney(order.totalAmount - Number(form.discountAmount), order.currency)}</strong>
        </p>
      </Card>
    </form>
  )
}
