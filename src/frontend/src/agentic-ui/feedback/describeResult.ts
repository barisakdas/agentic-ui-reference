import type { ExecutionResult, ExecutionStatus } from '../contracts/uiAction'

export const statusLabels: Record<ExecutionStatus, string> = {
  succeeded: 'Succeeded',
  failed: 'Failed',
  rejected: 'Rejected',
  needs_confirmation: 'Needs confirmation',
  skipped: 'Skipped',
}

/** A sentence based on what actually happened in the browser, not on what the model said. */
export function describeResult({ status, result, error }: ExecutionResult): string {
  if (status !== 'succeeded') return error?.message ?? 'İşlem tamamlanamadı.'
  return typeof result?.recordCount === 'number'
    ? `Ekran açıldı, ${result.recordCount} kayıt yüklendi.`
    : 'Ekran açıldı, veriler yüklendi.'
}
