import { QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { RouterProvider } from 'react-router'
import pendingCommand from '../../../../tests/contract/pending-command.json'
import { useUnsavedChanges } from '../agentic-ui/context/formState'
import { useAssistantSettings, useChat } from '../features/assistant/assistant'
import { createQueryClient } from './queryClient'
import { createAppRouter } from './router'

/** The whole application against a fake HTTP API. Chat responses are fixed, so no model is involved. */
const order = {
  id: 42, orderNumber: 'ORD-1042', customerName: 'Ayşe', status: 'confirmed', totalAmount: 4750, currency: 'TRY',
  createdAt: '2026-12-26T09:00:00Z', cancelledAt: null, discountAmount: 150, isClosed: false,
}
let requests: { method: string; url: string; body?: Record<string, unknown> }[]
let chatActions: object[]
let chatCommands: object[]
let approvalResponse: (url: string) => Response
let failLists: boolean

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
const requestsTo = (method: string, prefix: string) => requests.filter((r) => r.method === method && r.url.startsWith(prefix))

beforeEach(() => {
  requests = []
  chatActions = []
  chatCommands = []
  approvalResponse = () => json({ status: 'executed', command: null })
  failLists = false
  vi.stubGlobal('fetch', async (url: string, init?: RequestInit) => {
    const body = init?.body ? JSON.parse(String(init.body)) : undefined
    requests.push({ method: init?.method ?? 'GET', url, body })
    if (url === '/api/assistant/info') return json({ provider: 'mock', model: null, isMock: true, suggestions: [] })
    if (url === '/api/assistant/chat')
      return json({ message: 'MODEL METNİ', actions: chatActions, commands: chatCommands, trace: [] })
    if (url.startsWith('/api/agent/commands/')) return approvalResponse(url)
    if (url === '/api/orders/42') return json(init?.method === 'PUT' ? { ...order, ...body } : order)
    if (url.startsWith('/api/orders'))
      return failLists ? json({}, 400) : json({ items: [order], totalCount: 1, page: 1, pageSize: 20 })
    return json(url.endsWith('/categories') ? [] : { items: [], totalCount: 0, page: 1, pageSize: 20 })
  })
  useChat.setState({ messages: [] })
  useAssistantSettings.setState({ panelOpen: true, inspectorOpen: false, mode: 'agentic' })
  useUnsavedChanges.setState({ dirty: false })
})
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

function open(path: string) {
  window.history.replaceState(null, '', path)
  render(
    <QueryClientProvider client={createQueryClient()}>
      <RouterProvider router={createAppRouter()} />
    </QueryClientProvider>,
  )
}
async function say(text: string, ...actions: { type: string; payload: object }[]) {
  chatActions = actions.map((a, i) => ({ id: `a${i}`, version: 1, ...a }))
  await userEvent.type(screen.getByLabelText('Mesaj'), text)
  await userEvent.click(screen.getByRole('button', { name: 'Gönder' }))
}
const discountAction = {
  type: 'orders.discount.prepare',
  payload: { orderId: 42, orderNumber: 'ORD-1042', currentDiscount: 150, proposedDiscount: 350, currency: 'TRY' },
}

it('opens the list with filters and reports what was loaded', async () => {
  open('/orders/42')
  await screen.findByRole('heading', { name: 'ORD-1042' })
  await say('iptaller', { type: 'orders.list.open', payload: { status: 'cancelled', cancelledWithinHours: 24 } })

  await screen.findByText('Ekran açıldı, 1 kayıt yüklendi.')
  expect(window.location.search).toBe('?status=cancelled&cancelledWithinHours=24')
  expect(screen.getByLabelText('Sipariş durumu')).toHaveProperty('value', 'cancelled')
  expect(screen.getByText('MODEL METNİ')).toBeTruthy()
})

it('sends the current filters as context and merges a follow-up into them', async () => {
  open('/orders?status=cancelled&cancelledWithinHours=24')
  await screen.findByText('ORD-1042')
  await say('sadece bugün', { type: 'orders.filters.update', payload: { createdOn: 'today' } })

  await screen.findByText('Ekran açıldı, 1 kayıt yüklendi.')
  expect(requestsTo('POST', '/api/assistant/chat')[0].body?.context).toMatchObject({
    screenId: 'orders.list',
    filters: { status: 'cancelled', cancelledWithinHours: 24 },
  })
  expect(window.location.search).toBe('?status=cancelled&cancelledWithinHours=24&createdOn=today')
})

it('keeps working when scrollIntoView returns a promise, as newer browsers do', async () => {
  Element.prototype.scrollIntoView = (() => Promise.resolve()) as unknown as Element['scrollIntoView']
  open('/orders')
  await screen.findByText('ORD-1042')
  await say('tekrar', { type: 'orders.list.open', payload: {} })
  await screen.findByText('Ekran açıldı, 1 kayıt yüklendi.')
  Reflect.deleteProperty(Element.prototype, 'scrollIntoView')
})

it('succeeds when the requested screen is already open', async () => {
  open('/orders?status=cancelled')
  await screen.findByText('ORD-1042')
  await say('tekrar', { type: 'orders.list.open', payload: { status: 'cancelled' } })
  await screen.findByText('Ekran açıldı, 1 kayıt yüklendi.')
})

it('never claims success when the data fails to load', async () => {
  open('/orders/42')
  await screen.findByRole('heading', { name: 'ORD-1042' })
  failLists = true
  await say('listele', { type: 'orders.list.open', payload: {} })

  await screen.findByText('Ekran açıldı ama veriler yüklenemedi.')
  expect(screen.queryByText('MODEL METNİ')).toBeNull()
})

it('prepares the discount but writes only after the user saves', async () => {
  open('/orders/42')
  await screen.findByRole('heading', { name: 'ORD-1042' })
  await say('200 TL indirim', discountAction)

  await screen.findByText('MODEL METNİ')
  expect(screen.getByLabelText('İndirim (TRY)')).toHaveProperty('value', '350')
  expect(requestsTo('PUT', '/api')).toHaveLength(0)

  await userEvent.click(screen.getByRole('button', { name: 'Kaydet' }))
  await screen.findByRole('heading', { name: 'ORD-1042' })
  expect(requestsTo('PUT', '/api/orders/42')).toHaveLength(1)
  expect(requestsTo('PUT', '/api/orders/42')[0].body).toMatchObject({ discountAmount: 350 })
})

it('prepares the form again when it is already open', async () => {
  open('/orders/42/edit')
  await screen.findByLabelText('İndirim (TRY)')
  await say('200 TL indirim', discountAction)
  await screen.findByText('MODEL METNİ')
  expect(screen.getByLabelText('İndirim (TRY)')).toHaveProperty('value', '350')
})

it('does not prepare a form when the record changed in the meantime', async () => {
  open('/orders/42')
  await screen.findByRole('heading', { name: 'ORD-1042' })
  await say('indirim', { ...discountAction, payload: { ...discountAction.payload, currentDiscount: 100, proposedDiscount: 300 } })
  await screen.findByText('Kayıt bu sırada değişmiş, form hazırlanmadı.')
  expect(screen.getByLabelText('İndirim (TRY)')).toHaveProperty('value', '150')
})

it('keeps an unsaved form until the user decides', async () => {
  open('/orders/42/edit')
  await userEvent.type(await screen.findByLabelText('Müşteri adı'), ' Y')
  await say('listele', { type: 'orders.list.open', payload: {} })

  await screen.findByText('Açık formda kaydedilmemiş değişiklikler var.')
  expect(screen.getByLabelText('Müşteri adı')).toHaveProperty('value', 'Ayşe Y')

  await userEvent.click(screen.getByRole('button', { name: 'Değişiklikleri at ve devam et' }))
  await waitFor(() => expect(window.location.pathname).toBe('/orders'))
  await screen.findByText('Ekran açıldı, 1 kayıt yüklendi.')
})

it('warns when the user leaves an unsaved form, and keeps the conversation across pages', async () => {
  open('/orders/42/edit')
  await userEvent.type(await screen.findByLabelText('Müşteri adı'), ' Y')
  await say('merhaba')
  await screen.findByText('MODEL METNİ')

  await userEvent.click(screen.getByRole('link', { name: 'Ürünler' }))
  await screen.findByRole('alertdialog')
  expect(window.location.pathname).toBe('/orders/42/edit')
  await userEvent.click(screen.getByRole('button', { name: 'Değişiklikleri at' }))
  await screen.findByRole('heading', { name: 'Ürünler' })
  expect(screen.getByText('MODEL METNİ')).toBeTruthy()
})

it('executes a command only after the user approves it', async () => {
  chatCommands = [pendingCommand]
  open('/orders/42')
  await screen.findByRole('heading', { name: 'ORD-1042' })
  await say('200 TL uygula')

  await screen.findByText('4.600,00 TRY → 4.400,00 TRY')
  expect(requestsTo('POST', '/api/agent/commands')).toHaveLength(0)

  await userEvent.click(screen.getByRole('button', { name: 'Onayla' }))
  await screen.findByText('Onaylandı ve uygulandı.')
  expect(requestsTo('POST', '/api/agent/commands').map((r) => r.url)).toEqual(['/api/agent/commands/command-1/confirm'])
  expect(screen.queryByRole('button', { name: 'Onayla' })).toBeNull()
})

it('asks again when the record changed before the approval', async () => {
  chatCommands = [pendingCommand]
  const renewed = { ...pendingCommand, id: 'command-2', preview: [{ label: 'Toplam indirim', value: '500 → 700' }] }
  approvalResponse = (url) => json(url.includes('command-1') ? { status: 'pending_approval', command: renewed } : { status: 'executed', command: null })
  open('/orders/42')
  await screen.findByRole('heading', { name: 'ORD-1042' })
  await say('200 TL uygula')

  await userEvent.click(await screen.findByRole('button', { name: 'Onayla' }))
  await screen.findByText('500 → 700')
  await userEvent.click(screen.getByRole('button', { name: 'Onayla' }))
  await screen.findByText('Onaylandı ve uygulandı.')
})

it('does not run a command while a form has unsaved changes', async () => {
  chatCommands = [pendingCommand]
  open('/orders/42/edit')
  await userEvent.type(await screen.findByLabelText('Müşteri adı'), ' Y')
  await say('200 TL uygula')
  await userEvent.click(await screen.findByRole('button', { name: 'Onayla' }))
  await screen.findByText('Önce açık formdaki değişiklikleri kaydet veya formdan vazgeç.')
  expect(requestsTo('POST', '/api/agent/commands')).toHaveLength(0)
})
