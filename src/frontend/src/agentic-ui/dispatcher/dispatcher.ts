import type { z } from 'zod'
import { useUnsavedChanges } from '../context/formState'
import { useScreenContext } from '../context/screenContext'
import { CONTRACT_VERSION, uiActionSchema, type ExecutionResult, type ExecutionStatus, type ScreenResult } from '../contracts/uiAction'

/** What handlers may do. There is no API client here: a handler cannot write data. */
export interface HandlerContext {
  actionId: string
  navigate: (path: string) => Promise<void>
  currentPath: () => string
  refresh: () => void
}
export type HandlerServices = Omit<HandlerContext, 'actionId'>

export class ActionError extends Error {
  readonly code: string
  readonly result: ScreenResult | null
  constructor(code: string, message: string, result: ScreenResult | null = null) {
    super(message)
    this.code = code
    this.result = result
  }
}

export interface RegisteredAction {
  handlerName: string
  prepare: (payload: unknown) => ((context: HandlerContext) => Promise<ScreenResult>) | null
}
export type ActionRegistry = Readonly<Record<string, RegisteredAction>>

/** Ties an action type to its payload schema and handler. */
export function defineAction<Payload>(definition: {
  handlerName: string
  payload: z.ZodType<Payload>
  handler: (payload: Payload, context: HandlerContext) => Promise<ScreenResult>
}): RegisteredAction {
  return {
    handlerName: definition.handlerName,
    prepare: (payload) => {
      const parsed = definition.payload.safeParse(payload)
      return parsed.success ? (context) => definition.handler(parsed.data, context) : null
    },
  }
}

export interface DispatchOptions {
  registry: ActionRegistry
  services: HandlerServices
  /** Set only after the user agreed to lose the changes in the open form. */
  discardUnsavedChanges?: boolean
  onResult?: (result: ExecutionResult) => void
}

/** Runs actions in order. After the first one that does not succeed, the rest are skipped. */
export async function dispatchActions(actions: unknown[], options: DispatchOptions): Promise<ExecutionResult[]> {
  // Read once: the first action legitimately changes the context for the ones after it.
  const contextVersion = useScreenContext.getState().version
  const results: ExecutionResult[] = []
  let stopped = false

  for (const action of actions) {
    const result = stopped ? skipped(action) : await dispatchAction(action, contextVersion, options)
    if (result.status !== 'succeeded') stopped = true
    results.push(result)
    options.onResult?.(result)
  }
  return results
}

async function dispatchAction(raw: unknown, contextVersion: number, options: DispatchOptions): Promise<ExecutionResult> {
  const envelope = uiActionSchema.safeParse(raw)
  if (!envelope.success) return outcome(raw, 'rejected', null, 'invalid_action', 'Aksiyon sözleşmeye uymuyor.')

  const action = envelope.data
  if (action.version !== CONTRACT_VERSION)
    return outcome(action, 'rejected', null, 'unsupported_version', `Desteklenmeyen sözleşme sürümü: ${action.version}`)

  // Object.hasOwn keeps inherited names such as "constructor" from resolving to something.
  const registered = Object.hasOwn(options.registry, action.type) ? options.registry[action.type] : undefined
  if (!registered) return outcome(action, 'rejected', null, 'unknown_action', `Bilinmeyen aksiyon: ${action.type}`)

  const { handlerName } = registered
  const run = registered.prepare(action.payload)
  if (!run) return outcome(action, 'rejected', handlerName, 'invalid_payload', 'Aksiyonun parametreleri geçersiz.')

  if (action.expectedContextVersion !== undefined && action.expectedContextVersion !== contextVersion)
    return outcome(action, 'rejected', handlerName, 'stale_context', 'Bu sırada ekran değişti. Talebini yeniden yazar mısın?')

  const unsaved = useUnsavedChanges.getState()
  if (unsaved.dirty) {
    if (!options.discardUnsavedChanges)
      return outcome(action, 'needs_confirmation', handlerName, 'unsaved_changes', 'Açık formda kaydedilmemiş değişiklikler var.')
    unsaved.setDirty(false)
  }

  try {
    const result = await run({ ...options.services, actionId: action.id })
    return { actionId: action.id, status: 'succeeded', handler: handlerName, result, error: null }
  } catch (error) {
    if (error instanceof ActionError)
      return { ...outcome(action, 'failed', handlerName, error.code, error.message), result: error.result }
    console.error('UI action handler failed', error)
    return outcome(action, 'failed', handlerName, 'handler_error', 'İşlem beklenmeyen bir hata nedeniyle tamamlanamadı.')
  }
}

const actionId = (raw: unknown) =>
  typeof raw === 'object' && raw !== null && 'id' in raw && typeof raw.id === 'string' ? raw.id : 'unknown'

const outcome = (raw: unknown, status: ExecutionStatus, handler: string | null, code: string, message: string): ExecutionResult => ({
  actionId: actionId(raw),
  status,
  handler,
  result: null,
  error: { code, message },
})

const skipped = (raw: unknown) => outcome(raw, 'skipped', null, 'previous_action_failed', 'Önceki aksiyon tamamlanmadığı için çalıştırılmadı.')
