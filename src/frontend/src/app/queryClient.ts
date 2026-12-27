import { QueryClient } from '@tanstack/react-query'
import { ApiError } from '../lib/api'

export const createQueryClient = () =>
  new QueryClient({
    defaultOptions: {
      queries: {
        networkMode: 'always',
        refetchOnWindowFocus: false,
        // Client errors such as 404 will not improve by asking again.
        retry: (count, error) => count < 1 && !(error instanceof ApiError && error.status >= 400 && error.status < 500),
      },
    },
  })
