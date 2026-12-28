import { Button } from '../../components/ui'
import type { Approval } from './assistant'

/** Shows what an approval would change. Only a click on the button approves; a chat message never does. */
export function ApprovalCard({ approval, onDecide }: { approval: Approval; onDecide: (approved: boolean) => void }) {
  const { command, state, note } = approval
  const open = state === 'pending' || state === 'running'
  return (
    <section aria-label="Onay bekleyen işlem" className={`overflow-hidden rounded-lg border bg-white text-sm text-slate-900 ${open ? 'border-amber-400' : 'border-slate-200'}`}>
      <h3 className={`px-3 py-2 font-semibold ${open ? 'bg-amber-100 text-amber-950' : 'bg-slate-100'}`}>{open ? 'Onayın gerekiyor' : 'İşlem'}</h3>
      <dl className="grid grid-cols-[auto_1fr] gap-x-3 gap-y-1.5 p-3">
        {command.preview.map(({ label, value }) => (
          <div key={label} className="contents">
            <dt className="text-slate-600">{label}</dt>
            <dd className="text-right font-medium tabular-nums">{value}</dd>
          </div>
        ))}
      </dl>
      {note && <p role="status" className="px-3 pb-3">{note}</p>}
      {open && (
        <div className="flex gap-2 px-3 pb-3">
          <Button variant="primary" disabled={state === 'running'} onClick={() => onDecide(true)}>Onayla</Button>
          <Button disabled={state === 'running'} onClick={() => onDecide(false)}>Vazgeç</Button>
        </div>
      )}
    </section>
  )
}
