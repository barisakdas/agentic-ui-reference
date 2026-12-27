import { z } from 'zod'
import type { Filters } from '../../lib/filterUrl'

/** Must match UiAction.ContractVersion on the backend. */
export const CONTRACT_VERSION = 1

/** The envelope of every action. The payload is validated separately, by the schema in the registry. */
export const uiActionSchema = z.strictObject({
  id: z.string().min(1),
  version: z.number().int(),
  type: z.string().min(1),
  /** Present when the action is only valid on the screen state the agent saw. */
  expectedContextVersion: z.number().int().optional(),
  payload: z.record(z.string(), z.unknown()),
})
export type UiAction = z.infer<typeof uiActionSchema>

export type ExecutionStatus = 'succeeded' | 'failed' | 'rejected' | 'needs_confirmation' | 'skipped'

export interface ScreenResult {
  screenId: string
  /** The filters the screen actually shows, not the ones that were requested. */
  filters?: Partial<Filters>
  navigated: boolean
  /** Opening a screen and loading its data are two different facts. */
  dataLoaded: boolean
  recordCount?: number | null
}

export interface ExecutionResult {
  actionId: string
  status: ExecutionStatus
  handler: string | null
  result: ScreenResult | null
  error: { code: string; message: string } | null
}
