import { z } from 'zod'
import { sameFilters, type Filters } from '../../lib/filterUrl'
import { useFormDraftStore, waitForDraft, type FormDraft } from '../context/formState'
import { useScreenContext, waitForScreen } from '../context/screenContext'
import type { ScreenResult } from '../contracts/uiAction'
import { ActionError, type HandlerContext } from '../dispatcher/dispatcher'

const TIMEOUT_MS = 10_000

interface ExpectedScreen {
  screenId: string
  filters?: Partial<Filters>
  entityId?: number
}

/** Opens a screen and waits until that screen reports that its own data has loaded. */
export async function openScreen(path: string, expected: ExpectedScreen, context: HandlerContext): Promise<ScreenResult> {
  const startedAt = Date.now()
  if (context.currentPath() === path) context.refresh()
  else await context.navigate(path)

  const screen = await waitForScreen(
    (current) =>
      current.screenId === expected.screenId &&
      current.dataStatus !== 'loading' &&
      current.settledAt >= startedAt &&
      (!expected.filters || sameFilters(current.filters, expected.filters)) &&
      (!expected.entityId || current.dataStatus === 'error' || current.selectedEntity?.id === expected.entityId),
    TIMEOUT_MS,
  )

  const navigated = context.currentPath() === path
  const incomplete: ScreenResult = { screenId: expected.screenId, navigated, dataLoaded: false }
  if (!screen) throw new ActionError('timeout', 'Ekran zamanında yanıt vermedi.', incomplete)
  if (screen.dataStatus === 'error') throw new ActionError('data_load_failed', 'Ekran açıldı ama veriler yüklenemedi.', incomplete)
  return { screenId: screen.screenId, filters: screen.filters, navigated, dataLoaded: true, recordCount: screen.recordCount }
}

/** The filters currently on screen. Fails when another screen is open. */
export function currentFilters(screenId: string): Partial<Filters> {
  const screen = useScreenContext.getState()
  if (screen.screenId !== screenId) throw new ActionError('wrong_screen', 'Filtrelenecek liste şu anda açık değil.')
  return screen.filters
}

/** A change to the filters on screen: a value sets a filter, null removes it, a missing field leaves it alone. */
export type FilterPatch<T> = { [K in keyof T]?: T[K] | null }

/** Derives the patch schema from the filter schema, so both always know the same fields. */
export function filterPatchSchema<Shape extends z.ZodRawShape>(filters: z.ZodObject<Shape>) {
  const fields = Object.entries(filters.shape).map(([name, field]) => [name, (field as z.ZodType).nullable()])
  return z.strictObject(Object.fromEntries(fields)) as unknown as z.ZodType<FilterPatch<z.infer<typeof filters>>>
}

export function mergeFilters(current: Partial<Filters>, patch: FilterPatch<Partial<Filters>>): Partial<Filters> {
  return Object.fromEntries(Object.entries({ ...current, ...patch }).filter(([, value]) => value !== null && value !== undefined)) as Partial<Filters>
}

/** Opens an edit form and fills one field. Saving stays with the user. */
export async function prepareForm(path: string, screenId: string, draft: Omit<FormDraft, 'actionId'>, context: HandlerContext) {
  const result = await openScreen(path, { screenId, entityId: draft.entityId }, context)
  const drafts = useFormDraftStore.getState()
  // Prepared after the screen has loaded, so a form that is about to be refreshed cannot consume it.
  drafts.prepare({ ...draft, actionId: context.actionId })
  try {
    const outcome = await waitForDraft(context.actionId, TIMEOUT_MS)
    if (outcome === 'conflict') throw new ActionError('record_changed', 'Kayıt bu sırada değişmiş, form hazırlanmadı.', result)
    if (!outcome) throw new ActionError('timeout', 'Form zamanında hazırlanamadı.', result)
    return result
  } finally {
    drafts.clear()
  }
}
