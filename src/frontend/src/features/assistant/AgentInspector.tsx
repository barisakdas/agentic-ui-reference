import type { ReactNode } from 'react'
import { uiActionSchema } from '../../agentic-ui/contracts/uiAction'
import { describeResult, statusLabels } from '../../agentic-ui/feedback/describeResult'
import type { Approval, ChatMessage, ChatResponse } from './assistant'

/** Shows how a sentence became a frontend action. It never receives model reasoning, prompts or keys. */
export function AgentInspector({ message, response }: { message: ChatMessage; response: ChatResponse }) {
  if (response.trace.length === 0)
    return (
      <InspectorCard badge="No tool call" tone="neutral">
        <Row label="Kullanıcı talebi">{message.request}</Row>
      </InspectorCard>
    )

  return response.trace.map((call, index) => {
    const action = response.actions.map((a) => uiActionSchema.safeParse(a)).find((a) => a.data && a.data.id === call.actionId)?.data
    const result = message.results?.find((r) => r.actionId === call.actionId)
    const approval = call.commandId ? message.approval : undefined
    const badge = approval ? approvalLabels[approval.state] : result ? statusLabels[result.status] : call.actionId ? 'Running' : call.outcome === 'succeeded' ? 'Succeeded' : 'Rejected'
    const tone = badge === 'Succeeded' ? 'success' : badge === 'Running' || badge === 'Needs confirmation' || badge === 'Awaiting approval' ? 'neutral' : 'danger'

    return (
      <InspectorCard key={index} badge={badge} tone={tone}>
        <Row label="Kullanıcı talebi">{message.request}</Row>
        <Row label="Selected Tool"><Code>{call.tool}</Code></Row>
        <Row label="Tool Arguments"><Json value={call.arguments} /></Row>
        {action && (
          <Row label="UI Action">
            <Code>{action.type}</Code>
            <Json value={action} />
          </Row>
        )}
        {approval && (
          <Row label="Pending Command">
            <Code>{approval.command.type}</Code>
            <Json value={{ id: approval.command.id, payload: approval.command.payload, expiresAt: approval.command.expiresAt }} />
          </Row>
        )}
        {result?.handler && <Row label="Frontend Handler"><Code>{result.handler}</Code></Row>}
        <Row label="Execution Result">
          {result ? (
            <>
              {describeResult(result)}
              <Json value={{ status: result.status, result: result.result, error: result.error }} />
            </>
          ) : approval ? (
            (approval.note ?? 'Kullanıcının onayı bekleniyor, veri değişmedi.')
          ) : call.actionId ? (
            'Bekleniyor…'
          ) : (
            (call.error ?? 'Backend sorgusu tamamlandı, ekran değişmedi.')
          )}
        </Row>
      </InspectorCard>
    )
  })
}

const approvalLabels: Record<Approval['state'], string> = {
  pending: 'Awaiting approval',
  running: 'Running',
  executed: 'Succeeded',
  rejected: 'Declined',
  failed: 'Failed',
}

const badgeTones = {
  success: 'bg-emerald-950 text-emerald-400',
  danger: 'bg-red-950 text-red-300',
  neutral: 'bg-neutral-700 text-neutral-200',
}

function InspectorCard({ badge, tone, children }: { badge: string; tone: keyof typeof badgeTones; children: ReactNode }) {
  return (
    <section aria-label="Agent Inspector" className="rounded-xl bg-neutral-900 p-4 text-sm text-neutral-100">
      <header className="flex items-center justify-between border-b border-neutral-700 pb-3">
        <h3 className="font-semibold">Agent Inspector</h3>
        <span className={`rounded-full px-2 py-0.5 text-xs ${badgeTones[tone]}`}>{badge}</span>
      </header>
      <dl className="mt-3 space-y-3">{children}</dl>
    </section>
  )
}

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div>
      <dt className="text-xs text-neutral-400">{label}</dt>
      <dd className="mt-1 space-y-2 wrap-anywhere">{children}</dd>
    </div>
  )
}

const Code = ({ children }: { children: ReactNode }) => <code className="block w-fit rounded bg-neutral-800 px-1.5 py-0.5 text-xs font-semibold">{children}</code>

const Json = ({ value }: { value: unknown }) => (
  <pre className="overflow-x-auto rounded-lg bg-neutral-700/60 p-3 text-xs leading-relaxed">{JSON.stringify(value, null, 2)}</pre>
)
