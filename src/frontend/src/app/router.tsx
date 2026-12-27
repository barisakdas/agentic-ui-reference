import { createBrowserRouter } from 'react-router'
import { DashboardPage } from '../features/dashboard/DashboardPage'
import { OrderDetailPage } from '../features/orders/OrderDetailPage'
import { OrderEditPage } from '../features/orders/OrderEditPage'
import { OrderListPage } from '../features/orders/OrderListPage'
import { ProductDetailPage } from '../features/products/ProductDetailPage'
import { ProductEditPage } from '../features/products/ProductEditPage'
import { ProductListPage } from '../features/products/ProductListPage'
import { AppLayout } from './AppLayout'
import { NotFoundPage } from './NotFoundPage'

export const createAppRouter = () =>
  createBrowserRouter([
    {
      element: <AppLayout />,
      errorElement: <p role="alert" className="p-6 text-sm">Beklenmeyen bir hata oluştu. Sayfayı yenile.</p>,
      children: [
        { path: '/', element: <DashboardPage /> },
        { path: '/orders', element: <OrderListPage /> },
        { path: '/orders/:id', element: <OrderDetailPage /> },
        { path: '/orders/:id/edit', element: <OrderEditPage /> },
        { path: '/products', element: <ProductListPage /> },
        { path: '/products/:id', element: <ProductDetailPage /> },
        { path: '/products/:id/edit', element: <ProductEditPage /> },
        { path: '*', element: <NotFoundPage /> },
      ],
    },
  ])
