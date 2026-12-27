import { useEffect, useState } from 'react'
import { create } from 'zustand'

/** Whether the open form has unsaved changes. The dispatcher checks it before running an action. */
export const useUnsavedChanges = create<{ dirty: boolean; setDirty: (dirty: boolean) => void }>((set) => ({
  dirty: false,
  setDirty: (dirty) => set({ dirty }),
}))

export function useTrackUnsavedChanges(dirty: boolean) {
  useEffect(() => {
    useUnsavedChanges.getState().setDirty(dirty)
    return () => useUnsavedChanges.getState().setDirty(false)
  }, [dirty])
}

/** A field value prepared by the agent. It travels to the edit form in memory and is never sent to the API. */
export interface FormDraft {
  actionId: string
  entityType: string
  entityId: number
  field: string
  from: number
  to: number
}

export type DraftOutcome = 'applied' | 'conflict'

interface FormDraftState {
  draft: FormDraft | null
  outcome: { actionId: string; value: DraftOutcome } | null
  prepare: (draft: FormDraft) => void
  settle: (actionId: string, value: DraftOutcome) => void
  clear: () => void
}

export const useFormDraftStore = create<FormDraftState>((set) => ({
  draft: null,
  outcome: null,
  prepare: (draft) => set({ draft, outcome: null }),
  settle: (actionId, value) => set({ draft: null, outcome: { actionId, value } }),
  clear: () => set({ draft: null, outcome: null }),
}))

/** Applies a waiting draft to the form. Returns the applied draft so the form can show what changed. */
export function useFormDraft(entityType: string, entityId: number, record: object, apply: (field: string, value: number) => void) {
  const draft = useFormDraftStore((state) => state.draft)
  const [applied, setApplied] = useState<FormDraft | null>(null)

  useEffect(() => {
    if (!draft || draft.entityType !== entityType || draft.entityId !== entityId) return
    // The record changed after the agent read it, so the prepared value may be wrong.
    if ((record as Record<string, unknown>)[draft.field] !== draft.from) {
      useFormDraftStore.getState().settle(draft.actionId, 'conflict')
      return
    }
    apply(draft.field, draft.to)
    // The draft arrives from outside React, so there is no event handler that could set this.
    // oxlint-disable-next-line react/set-state-in-effect
    setApplied(draft)
    useFormDraftStore.getState().settle(draft.actionId, 'applied')
  }, [draft, entityType, entityId, record, apply])

  return applied
}

export function waitForDraft(actionId: string, timeoutMs: number): Promise<DraftOutcome | null> {
  const read = () => {
    const { outcome } = useFormDraftStore.getState()
    return outcome?.actionId === actionId ? outcome.value : null
  }
  return new Promise((resolve) => {
    const current = read()
    if (current) return resolve(current)
    const finish = (value: DraftOutcome | null) => {
      clearTimeout(timer)
      unsubscribe()
      resolve(value)
    }
    const timer = setTimeout(() => finish(null), timeoutMs)
    const unsubscribe = useFormDraftStore.subscribe(() => {
      const value = read()
      if (value) finish(value)
    })
  })
}
