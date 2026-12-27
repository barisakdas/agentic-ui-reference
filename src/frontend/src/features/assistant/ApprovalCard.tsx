import { Button } from '../../components/ui'
import type { Approval } from './assistant'

/** Shows what an approval would change. Only a click on the button approves; a chat message never does. */
export function ApprovalCard({ approval, onDecide }: { approval: Approval; onDecide: (approved: boolean) => void }) {
  const { command, state, note } = approval
  const open = state === 'pending' || state === 'running'
  return (
    <section aria-label="Onay bekleyen işlem" className="rounded-lg border border-amber-300 bg-amber-50 p-3 text-sm text-slate-900">
      <h3 className="font-semibold">{open ? 'Onayın gerekiyor' : 'İşlem'}</h3>
      <dl className="mt-2 grid grid-cols-[auto_1fr] gap-x-3 gap-y-1">
        {command.preview.map(({ label, value }) => (
          <div key={label} className="contents">
            <dt className="text-slate-600">{label}</dt>
            <dd className="text-right font-medium tabular-nums">{value}</dd>
          </div>
        ))}
      </dl>
      {note && <p role="status" className="mt-2">{note}</p>}
      {open && (
        <div className="mt-3 flex gap-2">
          <Button variant="primary" disabled={state === 'running'} onClick={() => onDecide(true)}>Onayla</Button>
          <Button disabled={state === 'running'} onClick={() => onDecide(false)}>Vazgeç</Button>
        </div>
      )}
    </section>
  )
}
