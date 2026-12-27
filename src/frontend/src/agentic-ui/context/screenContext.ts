import { useEffect } from 'react'
import { create } from 'zustand'
import type { Filters } from '../../lib/filterUrl'

export interface SelectedEntity {
  type: string
  id: number
  label: string
}

export interface ScreenSnapshot {
  screenId: string
  filters: Partial<Filters>
  selectedEntity: SelectedEntity | null
  dataStatus: 'loading' | 'loaded' | 'error'
  /** When the data shown was loaded, or failed to load. Lets handlers ignore older results. */
  settledAt: number
  recordCount: number | null
}

interface ScreenContextState extends ScreenSnapshot {
  /** Grows when the screen, its filters or the selected record change. Reloading data does not count. */
  version: number
  publish: (snapshot: ScreenSnapshot) => void
}

const identity = ({ screenId, filters, selectedEntity }: ScreenSnapshot) =>
  JSON.stringify([screenId, filters, selectedEntity?.type, selectedEntity?.id])

export const useScreenContext = create<ScreenContextState>((set, get) => ({
  screenId: 'unknown',
  filters: {},
  selectedEntity: null,
  dataStatus: 'loading',
  settledAt: 0,
  recordCount: null,
  version: 0,
  publish: (snapshot) => {
    const current = get()
    set({ ...snapshot, version: identity(current) === identity(snapshot) ? current.version : current.version + 1 })
  },
}))

/** Every screen calls this once to describe itself. Nothing else about the UI reaches the agent. */
export function usePublishScreenContext(snapshot: Partial<ScreenSnapshot> & { screenId: string }) {
  const serialized = JSON.stringify({
    filters: {},
    selectedEntity: null,
    dataStatus: 'loaded',
    settledAt: 0,
    recordCount: null,
    ...snapshot,
  } satisfies ScreenSnapshot)
  useEffect(() => {
    useScreenContext.getState().publish(JSON.parse(serialized) as ScreenSnapshot)
  }, [serialized])
}

interface QueryLike {
  isFetching: boolean
  isPending: boolean
  isError: boolean
  dataUpdatedAt: number
  errorUpdatedAt: number
}

export function queryStatus(query: QueryLike): Pick<ScreenSnapshot, 'dataStatus' | 'settledAt'> {
  return {
    dataStatus: query.isFetching ? 'loading' : query.isError ? 'error' : query.isPending ? 'loading' : 'loaded',
    settledAt: Math.max(query.dataUpdatedAt, query.errorUpdatedAt),
  }
}

/** The part of the context that is sent to the backend with each chat message. */
export function getRequestContext() {
  const { screenId, filters, selectedEntity, version } = useScreenContext.getState()
  return { screenId, filters, selectedEntity, version }
}

/** Resolves when a screen matching the predicate is published, or with null after the timeout. */
export function waitForScreen(matches: (screen: ScreenSnapshot) => boolean, timeoutMs: number): Promise<ScreenSnapshot | null> {
  return new Promise((resolve) => {
    if (matches(useScreenContext.getState())) return resolve(useScreenContext.getState())
    const finish = (screen: ScreenSnapshot | null) => {
      clearTimeout(timer)
      unsubscribe()
      resolve(screen)
    }
    const timer = setTimeout(() => finish(null), timeoutMs)
    const unsubscribe = useScreenContext.subscribe((screen) => {
      if (matches(screen)) finish(screen)
    })
  })
}
