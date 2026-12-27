import { z } from 'zod'
import { orderFilterSchema, orderPaths, type OrderFilters } from '../../features/orders/orders'
import { defineAction, type HandlerContext } from '../dispatcher/dispatcher'
import { currentFilters, filterPatchSchema, mergeFilters, type FilterPatch, openScreen, prepareForm } from './screenHandlers'

const orderRef = z.strictObject({ orderId: z.number().int().positive(), orderNumber: z.string() })
const discount = z.strictObject({
  ...orderRef.shape,
  currentDiscount: z.number().min(0),
  proposedDiscount: z.number().min(0),
  currency: z.string(),
})

const openOrderListHandler = (filters: OrderFilters, context: HandlerContext) =>
  openScreen(orderPaths.list(filters), { screenId: 'orders.list', filters }, context)

const updateOrderFiltersHandler = async (patch: FilterPatch<OrderFilters>, context: HandlerContext) =>
  openOrderListHandler(mergeFilters(currentFilters('orders.list'), patch) as OrderFilters, context)

const openOrderDetailHandler = ({ orderId }: z.infer<typeof orderRef>, context: HandlerContext) =>
  openScreen(orderPaths.detail(orderId), { screenId: 'orders.detail', entityId: orderId }, context)

const openOrderEditHandler = ({ orderId }: z.infer<typeof orderRef>, context: HandlerContext) =>
  openScreen(orderPaths.edit(orderId), { screenId: 'orders.edit', entityId: orderId }, context)

const prepareOrderDiscountHandler = (payload: z.infer<typeof discount>, context: HandlerContext) =>
  prepareForm(
    orderPaths.edit(payload.orderId),
    'orders.edit',
    { entityType: 'order', entityId: payload.orderId, field: 'discountAmount', from: payload.currentDiscount, to: payload.proposedDiscount },
    context,
  )

export const orderActions = {
  'orders.list.open': defineAction({ handlerName: 'openOrderListHandler', payload: orderFilterSchema, handler: openOrderListHandler }),
  'orders.filters.update': defineAction({
    handlerName: 'updateOrderFiltersHandler',
    payload: filterPatchSchema(orderFilterSchema),
    handler: updateOrderFiltersHandler,
  }),
  'orders.detail.open': defineAction({ handlerName: 'openOrderDetailHandler', payload: orderRef, handler: openOrderDetailHandler }),
  'orders.edit.open': defineAction({ handlerName: 'openOrderEditHandler', payload: orderRef, handler: openOrderEditHandler }),
  'orders.discount.prepare': defineAction({
    handlerName: 'prepareOrderDiscountHandler',
    payload: discount,
    handler: prepareOrderDiscountHandler,
  }),
}
