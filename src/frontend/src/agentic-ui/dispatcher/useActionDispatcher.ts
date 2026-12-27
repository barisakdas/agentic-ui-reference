import { useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { actionRegistry } from '../registry/registry'
import { dispatchActions, type DispatchOptions } from './dispatcher'

/** Connects the dispatcher to the router and the query cache of the running application. */
export function useActionDispatcher() {
  const navigate = useNavigate()
  const queryClient = useQueryClient()

  return (actions: unknown[], options: Pick<DispatchOptions, 'discardUnsavedChanges' | 'onResult'>) =>
    dispatchActions(actions, {
      ...options,
      registry: actionRegistry,
      services: {
        navigate: async (path) => {
          await navigate(path)
        },
        currentPath: () => window.location.pathname + window.location.search,
        refresh: () => void queryClient.invalidateQueries(),
      },
    })
}
