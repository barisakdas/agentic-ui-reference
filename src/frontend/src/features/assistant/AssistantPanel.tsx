import { useEffect, useRef, useState, type FormEvent } from 'react'
import { describeResult } from '../../agentic-ui/feedback/describeResult'
import { Icon } from '../../components/Icon'
import { Badge, Button, inputClass } from '../../components/ui'
import { AgentInspector } from './AgentInspector'
import { ApprovalCard } from './ApprovalCard'
import { useAssistant, useAssistantInfo, useAssistantSettings, type AssistantMode, type ChatMessage } from './assistant'

const modes: { value: AssistantMode; label: string; hint: string }[] = [
  { value: 'agentic', label: 'Agentic', hint: 'Ekranları, filtreleri ve formları kullanır.' },
  { value: 'conversational', label: 'Conversational', hint: 'Yalnızca sohbette yanıtlar, ekrana dokunmaz.' },
]

/** Knows nothing about orders or products. New capabilities do not require changes here. */
export function AssistantPanel() {
  const { messages, busy, send, confirm, decide } = useAssistant()
  const { mode, setMode, inspectorOpen, setInspectorOpen, setPanelOpen } = useAssistantSettings()
  const { data: info } = useAssistantInfo()
  const [text, setText] = useState('')
  const lastRequest = useRef<HTMLDivElement>(null)
  const lastRequestIndex = messages.findLastIndex((m) => m.role === 'user')

  useEffect(() => {
    // Braces matter: newer browsers return a promise here, and React would call it as a cleanup function.
    void lastRequest.current?.scrollIntoView?.({ block: 'start' })
  }, [messages])

  const submit = (event: FormEvent) => {
    event.preventDefault()
    const message = text.trim()
    if (!message || busy) return
    setText('')
    void send(message)
  }

  return (
    <aside aria-label="AI Assistant" className="flex shrink-0 flex-col border-slate-200 bg-white max-md:h-1/2 max-md:border-t md:w-80 md:border-l lg:w-96">
      <header className="space-y-3 border-b border-slate-200 p-4">
        <div className="flex items-center gap-2">
          <Icon name="assistant" className="size-4 text-accent-700" />
          <h2 className="shrink-0 text-sm font-semibold">AI Assistant</h2>
          <span className="min-w-0 truncate">
            {info && (info.isMock ? <Badge tone="warning">Mock AI, gerçek model değil</Badge> : <Badge>{info.model ?? info.provider}</Badge>)}
          </span>
          <button type="button" aria-label="Paneli kapat" title="Paneli kapat" onClick={() => setPanelOpen(false)} className="-my-2 -mr-2 ml-auto rounded-md p-2 text-slate-500 hover:bg-slate-100 hover:text-slate-900 focus-visible:outline-2 focus-visible:outline-accent-700">
            <Icon name="close" />
          </button>
        </div>
        <fieldset>
          <legend className="sr-only">Çalışma modu</legend>
          <div className="grid grid-cols-2 gap-1 rounded-md bg-slate-100 p-1">
            {modes.map(({ value, label }) => (
              <label key={value} className="cursor-pointer rounded px-2 py-1 text-center text-xs font-medium text-slate-600 has-checked:bg-white has-checked:text-slate-900 has-checked:shadow-xs has-focus-visible:outline-2 has-focus-visible:outline-accent-700">
                <input type="radio" name="mode" className="sr-only" checked={mode === value} onChange={() => setMode(value)} />
                {label}
              </label>
            ))}
          </div>
        </fieldset>
        <div className="flex items-start justify-between gap-4 text-xs">
          <p className="text-pretty text-slate-600">{modes.find((m) => m.value === mode)?.hint}</p>
          <label className="flex shrink-0 items-center gap-1.5 text-slate-700">
            <input type="checkbox" checked={inspectorOpen} onChange={(e) => setInspectorOpen(e.target.checked)} />
            Agent Inspector
          </label>
        </div>
      </header>

      <div role="log" aria-live="polite" className="flex-1 space-y-4 overflow-y-auto p-4">
        {messages.length === 0 && (
          <>
            <p className="text-sm text-slate-600">Bir örnek seç veya isteğini yaz.</p>
            <ul className="space-y-2">
              {info?.suggestions.map((suggestion) => (
                <li key={suggestion}>
                  <button type="button" onClick={() => setText(suggestion)} className="w-full rounded-md border border-slate-200 px-3 py-2 text-left text-sm text-slate-700 transition-colors hover:border-accent-700 hover:bg-accent-50 focus-visible:outline-2 focus-visible:outline-accent-700">
                    {suggestion}
                  </button>
                </li>
              ))}
            </ul>
          </>
        )}
        {messages.map((message, index) => (
          <div key={message.id} ref={index === lastRequestIndex ? lastRequest : undefined} className="scroll-mt-4">
            <Message
              message={message}
              showInspector={inspectorOpen}
              onConfirm={(discard) => void confirm(message, discard)}
              onDecide={(approved) => void decide(message, approved)}
            />
          </div>
        ))}
      </div>

      <form onSubmit={submit} className="flex gap-2 border-t border-slate-200 p-3">
        <input aria-label="Mesaj" className={inputClass} maxLength={2000} placeholder="Ne yapmak istiyorsun?" value={text} onChange={(e) => setText(e.target.value)} />
        <Button variant="primary" type="submit" disabled={busy || !text.trim()}>Gönder</Button>
      </form>
    </aside>
  )
}

interface MessageProps {
  message: ChatMessage
  showInspector: boolean
  onConfirm: (discard: boolean) => void
  onDecide: (approved: boolean) => void
}

function Message({ message, showInspector, onConfirm, onDecide }: MessageProps) {
  if (message.role === 'user')
    return <p className="ml-auto w-fit max-w-[88%] rounded-lg bg-navy-800 px-3 py-2 text-sm wrap-anywhere text-white">{message.text}</p>

  const succeeded = message.phase === 'done' && message.results?.length && message.results.every((r) => r.status === 'succeeded')
  return (
    <div className="space-y-2">
      <div className={`mr-4 rounded-lg px-3 py-2 text-sm wrap-anywhere whitespace-pre-line ${message.phase === 'error' ? 'bg-red-50 text-red-800' : 'bg-slate-100 text-slate-900'}`}>
        {message.phase === 'thinking' && 'Düşünüyor…'}
        {message.phase === 'executing' && 'Çalıştırılıyor…'}
        {message.text}
        {succeeded && <p className="mt-1 text-xs text-emerald-800">{describeResult(message.results!.at(-1)!)}</p>}
      </div>
      {message.phase === 'awaiting_confirmation' && (
        <div className="flex gap-2">
          <Button onClick={() => onConfirm(false)}>Formda kal</Button>
          <Button variant="primary" onClick={() => onConfirm(true)}>Değişiklikleri at ve devam et</Button>
        </div>
      )}
      {message.approval && message.phase === 'done' && <ApprovalCard approval={message.approval} onDecide={onDecide} />}
      {showInspector && message.response && <AgentInspector message={message} response={message.response} />}
    </div>
  )
}
