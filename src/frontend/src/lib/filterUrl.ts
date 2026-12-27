import type { z } from 'zod'

export type FilterValue = string | number | boolean
export type Filters = Record<string, FilterValue>

/** The URL is the single source of truth for filters, whoever sets them: the user or the agent. */
export function withFilters(path: string, filters: Partial<Filters>): string {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(filters))
    if (value !== undefined && value !== '') params.set(key, String(value))
  const search = params.toString()
  return search ? `${path}?${search}` : path
}

/** Reads the filters a schema knows about. Unknown keys and invalid values in the URL are ignored. */
export function readFilters<S extends z.ZodObject>(schema: S, params: URLSearchParams): z.infer<S> {
  const filters: Record<string, unknown> = {}
  for (const [key, field] of Object.entries(schema.shape)) {
    const raw = params.get(key)
    if (!raw) continue
    const candidates = [raw, Number(raw), raw === 'true' ? true : raw === 'false' ? false : undefined]
    for (const candidate of candidates) {
      if (candidate === undefined) continue
      const parsed = (field as z.ZodType).safeParse(candidate)
      if (parsed.success) {
        filters[key] = parsed.data
        break
      }
    }
  }
  return filters as z.infer<S>
}

export function sameFilters(a: Partial<Filters>, b: Partial<Filters>): boolean {
  const keys = new Set([...Object.keys(a), ...Object.keys(b)])
  return [...keys].every((key) => a[key] === b[key])
}
