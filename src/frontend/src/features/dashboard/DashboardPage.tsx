import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { queryStatus, usePublishScreenContext } from '../../agentic-ui/context/screenContext'
import { Card, PageHeader, QueryState } from '../../components/ui'
import { api } from '../../lib/api'
import { OrderTable } from '../orders/OrderListPage'
import { orderPaths, type Order } from '../orders/orders'
import { productPaths } from '../products/products'

interface DashboardSummary {
  ordersCreatedToday: number
  pendingOrders: number
  cancelledLast24Hours: number
  activeProducts: number
  outOfStockProducts: number
  recentOrders: Order[]
}

export function DashboardPage() {
  const query = useQuery({ queryKey: ['dashboard'], queryFn: () => api.get<DashboardSummary>('/api/dashboard') })
  usePublishScreenContext({ screenId: 'dashboard', ...queryStatus(query) })

  if (!query.data || query.isError) return <QueryState error={query.error} onRetry={() => void query.refetch()} />
  const data = query.data
  const stats = [
    { label: 'Bugün oluşturulan sipariş', value: data.ordersCreatedToday, to: orderPaths.list({ createdOn: 'today' }) },
    { label: 'Bekleyen sipariş', value: data.pendingOrders, to: orderPaths.list({ status: 'pending' }) },
    { label: 'Son 24 saatte iptal', value: data.cancelledLast24Hours, to: orderPaths.list({ status: 'cancelled', cancelledWithinHours: 24 }) },
    { label: 'Aktif ürün', value: data.activeProducts, to: productPaths.list({ isActive: true }) },
    { label: 'Stokta olmayan ürün', value: data.outOfStockProducts, to: productPaths.list({ stockStatus: 'outOfStock' }) },
  ]

  return (
    <>
      <PageHeader title="Panel" />
      <ul className="mb-6 grid grid-cols-[repeat(auto-fit,minmax(7.5rem,1fr))] gap-3">
        {stats.map(({ label, value, to }) => (
          <li key={label}>
            <Link to={to} className="flex h-full flex-col justify-between gap-3 rounded-lg border border-slate-200 bg-white p-4 transition-colors hover:border-accent-700 focus-visible:outline-2 focus-visible:outline-accent-700">
              <span className="text-sm text-pretty text-slate-600">{label}</span>
              <span className="text-3xl font-semibold tracking-tight tabular-nums">{value}</span>
            </Link>
          </li>
        ))}
      </ul>
      <h2 className="mb-3 font-semibold">Son siparişler</h2>
      <Card>
        <OrderTable orders={data.recentOrders} />
      </Card>
    </>
  )
}
