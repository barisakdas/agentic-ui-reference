import { useEffect, useState, type ButtonHTMLAttributes, type ReactNode } from 'react'

export const inputClass =
  'w-full rounded-md border border-slate-300 bg-white px-2.5 py-1.5 text-sm text-slate-900 focus:border-accent-700 focus:outline-2 focus:outline-accent-700/30 disabled:bg-slate-100 disabled:text-slate-500'

export function Button({ variant = 'secondary', className = '', ...props }: ButtonHTMLAttributes<HTMLButtonElement> & { variant?: 'primary' | 'secondary' }) {
  const colors =
    variant === 'primary'
      ? 'bg-accent-700 text-white hover:bg-accent-800'
      : 'border border-slate-300 bg-white text-slate-800 hover:bg-slate-50'
  return (
    <button
      type="button"
      className={`rounded-md px-3 py-1.5 text-sm font-medium transition-[background-color,scale] duration-150 active:scale-[0.97] motion-reduce:transition-none focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent-700 disabled:cursor-not-allowed disabled:opacity-50 ${colors} ${className}`}
      {...props}
    />
  )
}

export function PageHeader({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <header className="mb-5 flex flex-wrap items-center justify-between gap-3">
      <h1 className="text-2xl font-semibold tracking-tight text-balance text-slate-900">{title}</h1>
      <div className="flex gap-2">{children}</div>
    </header>
  )
}

export function Card({ children, className = '' }: { children: ReactNode; className?: string }) {
  return <section className={`rounded-lg border border-slate-200 bg-white ${className}`}>{children}</section>
}

/** `active` marks a filter that narrows the list, so a filter set by the agent is easy to spot. */
export function Field({ label, active, children }: { label: string; active?: boolean; children: ReactNode }) {
  return (
    <label className={`block min-w-0 text-xs font-medium ${active ? 'text-accent-800 *:[input,select]:border-accent-700 *:[input,select]:bg-accent-50' : 'text-slate-600'}`}>
      <span className="mb-1 block">{label}</span>
      {children}
    </label>
  )
}

const tones = {
  neutral: 'bg-slate-100 text-slate-700',
  info: 'bg-blue-50 text-blue-800',
  success: 'bg-emerald-50 text-emerald-800',
  warning: 'bg-amber-50 text-amber-900',
  danger: 'bg-red-50 text-red-800',
}
export type Tone = keyof typeof tones

export function Badge({ tone = 'neutral', children }: { tone?: Tone; children: ReactNode }) {
  return <span className={`inline-block rounded px-2 py-0.5 text-xs font-medium whitespace-nowrap ${tones[tone]}`}>{children}</span>
}

export function Notice({ tone, children }: { tone: 'warning' | 'danger'; children: ReactNode }) {
  return (
    <div role="alert" className={`mb-4 rounded-md px-3 py-2 text-sm ${tones[tone]}`}>
      {children}
    </div>
  )
}

/** Loading and error states shared by every screen that shows server data. */
export function QueryState({ error, onRetry }: { error: Error | null; onRetry: () => void }) {
  if (!error) return <p className="p-6 text-sm text-slate-500">Yükleniyor…</p>
  return (
    <div role="alert" className="flex items-center gap-3 p-6 text-sm text-red-800">
      {error.message}
      <Button onClick={onRetry}>Tekrar dene</Button>
    </div>
  )
}

export function Details({ items }: { items: [string, ReactNode][] }) {
  return (
    <dl className="grid grid-cols-[repeat(auto-fit,minmax(11rem,1fr))] gap-5 p-5">
      {items.map(([label, value]) => (
        <div key={label}>
          <dt className="text-xs text-slate-500">{label}</dt>
          <dd className="mt-1 text-sm text-slate-900">{value}</dd>
        </div>
      ))}
    </dl>
  )
}

export function Pagination({ page, pageSize, totalCount, onChange }: { page: number; pageSize: number; totalCount: number; onChange: (page: number) => void }) {
  const pages = Math.max(1, Math.ceil(totalCount / pageSize))
  return (
    <footer className="flex items-center justify-between border-t border-slate-200 px-4 py-2.5 text-sm text-slate-600">
      <span>{totalCount} kayıt</span>
      <span className="flex items-center gap-2">
        <Button disabled={page <= 1} onClick={() => onChange(page - 1)}>Önceki</Button>
        {page} / {pages}
        <Button disabled={page >= pages} onClick={() => onChange(page + 1)}>Sonraki</Button>
      </span>
    </footer>
  )
}

/** A text filter that commits shortly after typing stops and follows changes made from outside. */
export function TextFilter({ label, value, type = 'text', onCommit }: { label: string; value: string; type?: 'text' | 'number'; onCommit: (value: string) => void }) {
  const [draft, setDraft] = useState(value)
  const [lastValue, setLastValue] = useState(value)
  if (value !== lastValue) {
    setLastValue(value)
    setDraft(value)
  }
  useEffect(() => {
    if (draft === value) return
    const timer = setTimeout(() => onCommit(draft), 350)
    return () => clearTimeout(timer)
  }, [draft, value, onCommit])

  return (
    <Field label={label} active={value !== ''}>
      <input className={inputClass} type={type} min={type === 'number' ? 0 : undefined} value={draft} onChange={(e) => setDraft(e.target.value)} />
    </Field>
  )
}
