import { z } from 'zod'

/**
 * An operation waiting for the user's approval. The backend writes the preview, so the UI can show any command
 * without knowing what an order or a discount is.
 */
export const pendingCommandSchema = z.strictObject({
  id: z.string().min(1),
  status: z.literal('pending_approval'),
  type: z.string().min(1),
  payload: z.record(z.string(), z.unknown()),
  preview: z.array(z.strictObject({ label: z.string(), value: z.string() })).min(1),
  expiresAt: z.iso.datetime(),
})
export type PendingCommand = z.infer<typeof pendingCommandSchema>

/** Answer of the confirm and reject endpoints. A new command means the data changed and nothing was executed. */
export const approvalResultSchema = z.strictObject({
  status: z.enum(['executed', 'rejected', 'pending_approval']),
  command: pendingCommandSchema.nullable(),
})
