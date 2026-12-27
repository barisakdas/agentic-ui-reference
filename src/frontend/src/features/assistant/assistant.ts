import { useQuery, useQueryClient } from '@tanstack/react-query'
import { z } from 'zod'
import { create } from 'zustand'
import { persist } from 'zustand/middleware'
import { useUnsavedChanges } from '../../agentic-ui/context/formState'
import { getRequestContext } from '../../agentic-ui/context/screenContext'
import { approvalResultSchema, pendingCommandSchema, type PendingCommand } from '../../agentic-ui/contracts/pendingCommand'
import type { ExecutionResult } from '../../agentic-ui/contracts/uiAction'
import { useActionDispatcher } from '../../agentic-ui/dispatcher/useActionDispatcher'
import { describeResult } from '../../agentic-ui/feedback/describeResult'
import { api } from '../../lib/api'

export type AssistantMode = 'agentic' | 'conversational'

/** Actions stay unknown here on purpose. Only the dispatcher decides whether they are valid. */
const chatResponseSchema = z.object({
  message: z.string(),
  actions: z.array(z.unknown()),
  /** At most one, so that every approval covers a single visible change. */
  commands: z.array(pendingCommandSchema).max(1),
  trace: z.array(
    z.object({
      tool: z.string(),
      category: z.string(),
      arguments: z.record(z.string(), z.unknown()),
      outcome: z.enum(['succeeded', 'rejected']),
      error: z.string().nullable(),
      actionId: z.string().nullable(),
      commandId: z.string().nullable(),
    }),
  ),
})
export type ChatResponse = z.infer<typeof chatResponseSchema>

export interface Approval {
  command: PendingCommand
  state: 'pending' | 'running' | 'executed' | 'rejected' | 'failed'
  note?: string
}

export interface ChatMessage {
  id: string
  role: 'user' | 'assistant'
  text: string
  phase: 'thinking' | 'executing' | 'awaiting_confirmation' | 'done' | 'error'
  request?: string
  response?: ChatResponse
  results?: ExecutionResult[]
  approval?: Approval
}

interface AssistantInfo {
  provider: string
  model: string | null
  isMock: boolean
  suggestions: string[]
}

export const useAssistantInfo = () =>
  useQuery({ queryKey: ['assistant-info'], queryFn: () => api.get<AssistantInfo>('/api/assistant/info'), staleTime: Infinity })

interface Settings {
  panelOpen: boolean
  inspectorOpen: boolean
  mode: AssistantMode
  setPanelOpen: (panelOpen: boolean) => void
  setInspectorOpen: (inspectorOpen: boolean) => void
  setMode: (mode: AssistantMode) => void
}

export const useAssistantSettings = create<Settings>()(
  persist(
    (set) => ({
      panelOpen: true,
      inspectorOpen: true,
      mode: 'agentic',
      setPanelOpen: (panelOpen) => set({ panelOpen }),
      setInspectorOpen: (inspectorOpen) => set({ inspectorOpen }),
      setMode: (mode) => set({ mode }),
    }),
    { name: 'assistant-settings' },
  ),
)

/** Lives outside the component tree, so the conversation survives navigation and closing the panel. */
export const useChat = create<{ messages: ChatMessage[] }>(() => ({ messages: [] }))

const add = (message: ChatMessage) => useChat.setState((s) => ({ messages: [...s.messages, message] }))
const patch = (id: string, changes: Partial<ChatMessage>) =>
  useChat.setState((s) => ({ messages: s.messages.map((m) => (m.id === id ? { ...m, ...changes } : m)) }))

const recentHistory = () =>
  useChat
    .getState()
    .messages.filter((m) => m.phase === 'done' && m.text)
    .slice(-10)
    // The outcome of an approval is included, so the model does not assume it from its own sentence.
    .map(({ role, text, approval }) => ({ role, text: [text, approval?.note].filter(Boolean).join(' ').slice(0, 2000) }))

export function useAssistant() {
  const dispatch = useActionDispatcher()
  const queryClient = useQueryClient()
  const messages = useChat((state) => state.messages)
  const busy = messages.some((m) => m.phase === 'thinking' || m.phase === 'executing')

  async function run(id: string, response: ChatResponse, discardUnsavedChanges: boolean, finished: ExecutionResult[] = []) {
    patch(id, { phase: 'executing' })
    const results = [...finished]
    await dispatch(response.actions.slice(finished.length), {
      discardUnsavedChanges,
      onResult: (result) => {
        results.push(result)
        patch(id, { results: [...results] })
      },
    })
    const problem = results.find((r) => r.status !== 'succeeded')
    if (problem?.status === 'needs_confirmation') return patch(id, { phase: 'awaiting_confirmation', text: describeResult(problem) })
    // The model's sentence is shown only when the browser confirms the work.
    patch(id, { phase: 'done', text: problem ? describeResult(problem) : response.message })
  }

  async function send(text: string) {
    const history = recentHistory()
    const id = crypto.randomUUID()
    add({ id: crypto.randomUUID(), role: 'user', text, phase: 'done' })
    add({ id, role: 'assistant', text: '', phase: 'thinking', request: text })
    try {
      const body = { message: text, mode: useAssistantSettings.getState().mode, history, context: getRequestContext() }
      const parsed = chatResponseSchema.safeParse(await api.post('/api/assistant/chat', body, 90_000))
      if (!parsed.success) throw new Error('Sunucudan beklenmeyen bir yanıt geldi.')
      const [command] = parsed.data.commands
      patch(id, { response: parsed.data, approval: command && { command, state: 'pending' } })
      if (parsed.data.actions.length > 0) await run(id, parsed.data, false)
      else patch(id, { phase: 'done', text: parsed.data.message })
    } catch (error) {
      patch(id, { phase: 'error', text: error instanceof Error ? error.message : 'Bir hata oluştu.' })
    }
  }

  /** The user's answer when an action would discard unsaved form changes. */
  async function confirm(message: ChatMessage, discard: boolean) {
    if (!message.response) return
    if (discard) return run(message.id, message.response, true, message.results?.filter((r) => r.status === 'succeeded'))
    patch(message.id, { phase: 'done', text: 'Tamam, formda kaldın. Ekran değiştirilmedi.' })
  }

  /** The user's answer to a pending command. The backend decides whether the approval is still valid. */
  async function decide({ id, approval }: ChatMessage, approved: boolean) {
    if (!approval) return
    const settle = (state: Approval['state'], note?: string, command = approval.command) =>
      patch(id, { approval: { command, state, note } })

    // Executing now would leave the open form with old values, and saving it would undo the command.
    if (approved && useUnsavedChanges.getState().dirty)
      return settle('pending', 'Önce açık formdaki değişiklikleri kaydet veya formdan vazgeç.')

    settle('running')
    try {
      const path = `/api/agent/commands/${encodeURIComponent(approval.command.id)}/${approved ? 'confirm' : 'reject'}`
      const result = approvalResultSchema.parse(await api.post(path, {}))
      if (result.command) return settle('pending', 'Kayıt bu sırada değişti. Güncel değerleri kontrol edip yeniden onayla.', result.command)
      if (result.status === 'rejected') return settle('rejected', 'Vazgeçildi, hiçbir şey değişmedi.')
      settle('executed', 'Onaylandı ve uygulandı.')
      void queryClient.invalidateQueries()
    } catch (error) {
      settle('failed', error instanceof Error ? error.message : 'İşlem tamamlanamadı.')
    }
  }

  return { messages, busy, send, confirm, decide }
}
