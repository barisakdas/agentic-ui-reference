import { useQuery } from '@tanstack/react-query'
import { z } from 'zod'
import { api, type Page } from '../../lib/api'
import { withFilters } from '../../lib/filterUrl'

export interface Product {
  id: number
  name: string
  sku: string
  category: string
  price: number
  stockQuantity: number
  isActive: boolean
  createdAt: string
}

/** Validates filters coming from the URL and from agent actions. */
export const productFilterSchema = z.strictObject({
  name: z.string().max(100).optional(),
  category: z.string().max(100).optional(),
  isActive: z.boolean().optional(),
  stockStatus: z.enum(['inStock', 'outOfStock']).optional(),
  minPrice: z.number().min(0).optional(),
  maxPrice: z.number().min(0).optional(),
})
export type ProductFilters = z.infer<typeof productFilterSchema>

export const productPaths = {
  list: (filters: ProductFilters = {}) => withFilters('/products', filters),
  detail: (id: number) => `/products/${id}`,
  edit: (id: number) => `/products/${id}/edit`,
}

export const useProducts = (filters: ProductFilters, page: number) =>
  useQuery({
    queryKey: ['products', 'list', filters, page],
    queryFn: () => api.get<Page<Product>>(withFilters('/api/products', { ...filters, page })),
  })

export const useProduct = (id: string | undefined) =>
  useQuery({ queryKey: ['products', 'detail', id], queryFn: () => api.get<Product>(`/api/products/${id}`) })

export const useCategories = () =>
  useQuery({ queryKey: ['products', 'categories'], queryFn: () => api.get<string[]>('/api/products/categories') })
