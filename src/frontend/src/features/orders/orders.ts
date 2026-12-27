import { useQuery } from '@tanstack/react-query'
import { z } from 'zod'
import type { Tone } from '../../components/ui'
import { api, type Page } from '../../lib/api'
import { withFilters } from '../../lib/filterUrl'

export const orderStatuses = ['pending', 'confirmed', 'shipped', 'delivered', 'cancelled'] as const
export type OrderStatus = (typeof orderStatuses)[number]

export const orderStatusLabels: Record<OrderStatus, { label: string; tone: Tone }> = {
  pending: { label: 'Bekliyor', tone: 'warning' },
  confirmed: { label: 'Onaylandı', tone: 'info' },
  shipped: { label: 'Kargoda', tone: 'info' },
  delivered: { label: 'Teslim edildi', tone: 'success' },
  cancelled: { label: 'İptal edildi', tone: 'danger' },
}

export interface Order {
  id: number
  orderNumber: string
  customerName: string
  status: OrderStatus
  totalAmount: number
  currency: string
  createdAt: string
  cancelledAt: string | null
  discountAmount: number
  isClosed: boolean
}

/** Validates filters coming from the URL and from agent actions. */
export const orderFilterSchema = z.strictObject({
  orderNumber: z.string().max(100).optional(),
  status: z.enum(orderStatuses).optional(),
  customerName: z.string().max(100).optional(),
  createdOn: z.enum(['today']).optional(),
  createdFrom: z.iso.date().optional(),
  createdTo: z.iso.date().optional(),
  cancelledFrom: z.iso.date().optional(),
  cancelledTo: z.iso.date().optional(),
  cancelledWithinHours: z.number().int().min(1).max(168).optional(),
})
export type OrderFilters = z.infer<typeof orderFilterSchema>

export const orderPaths = {
  list: (filters: OrderFilters = {}) => withFilters('/orders', filters),
  detail: (id: number) => `/orders/${id}`,
  edit: (id: number) => `/orders/${id}/edit`,
}

export const useOrders = (filters: OrderFilters, page: number) =>
  useQuery({
    queryKey: ['orders', 'list', filters, page],
    queryFn: () => api.get<Page<Order>>(withFilters('/api/orders', { ...filters, page })),
  })

export const useOrder = (id: string | undefined) =>
  useQuery({ queryKey: ['orders', 'detail', id], queryFn: () => api.get<Order>(`/api/orders/${id}`) })
