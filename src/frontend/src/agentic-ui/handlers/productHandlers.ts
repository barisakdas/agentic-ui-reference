import { z } from 'zod'
import { productFilterSchema, productPaths, type ProductFilters } from '../../features/products/products'
import { defineAction, type HandlerContext } from '../dispatcher/dispatcher'
import { currentFilters, filterPatchSchema, mergeFilters, type FilterPatch, openScreen, prepareForm } from './screenHandlers'

const productRef = z.strictObject({ productId: z.number().int().positive(), name: z.string() })
const priceChange = z.strictObject({ ...productRef.shape, currentPrice: z.number(), proposedPrice: z.number().positive() })

const openProductListHandler = (filters: ProductFilters, context: HandlerContext) =>
  openScreen(productPaths.list(filters), { screenId: 'products.list', filters }, context)

const updateProductFiltersHandler = async (patch: FilterPatch<ProductFilters>, context: HandlerContext) =>
  openProductListHandler(mergeFilters(currentFilters('products.list'), patch) as ProductFilters, context)

const openProductDetailHandler = ({ productId }: z.infer<typeof productRef>, context: HandlerContext) =>
  openScreen(productPaths.detail(productId), { screenId: 'products.detail', entityId: productId }, context)

const openProductEditHandler = ({ productId }: z.infer<typeof productRef>, context: HandlerContext) =>
  openScreen(productPaths.edit(productId), { screenId: 'products.edit', entityId: productId }, context)

const prepareProductPriceHandler = (payload: z.infer<typeof priceChange>, context: HandlerContext) =>
  prepareForm(
    productPaths.edit(payload.productId),
    'products.edit',
    { entityType: 'product', entityId: payload.productId, field: 'price', from: payload.currentPrice, to: payload.proposedPrice },
    context,
  )

export const productActions = {
  'products.list.open': defineAction({ handlerName: 'openProductListHandler', payload: productFilterSchema, handler: openProductListHandler }),
  'products.filters.update': defineAction({
    handlerName: 'updateProductFiltersHandler',
    payload: filterPatchSchema(productFilterSchema),
    handler: updateProductFiltersHandler,
  }),
  'products.detail.open': defineAction({ handlerName: 'openProductDetailHandler', payload: productRef, handler: openProductDetailHandler }),
  'products.edit.open': defineAction({ handlerName: 'openProductEditHandler', payload: productRef, handler: openProductEditHandler }),
  'products.price.prepare': defineAction({
    handlerName: 'prepareProductPriceHandler',
    payload: priceChange,
    handler: prepareProductPriceHandler,
  }),
}
