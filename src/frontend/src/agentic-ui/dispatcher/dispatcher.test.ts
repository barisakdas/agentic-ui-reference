import { beforeEach, describe, expect, it, vi } from 'vitest'
import { z } from 'zod'
import pendingCommandSample from '../../../../../tests/contract/pending-command.json'
import contractSamples from '../../../../../tests/contract/ui-actions.json'
import { useUnsavedChanges } from '../context/formState'
import { useScreenContext } from '../context/screenContext'
import { pendingCommandSchema } from '../contracts/pendingCommand'
import { uiActionSchema } from '../contracts/uiAction'
import { mergeFilters } from '../handlers/screenHandlers'
import { actionRegistry } from '../registry/registry'
import { ActionError, defineAction, dispatchActions, type HandlerServices } from './dispatcher'

const services: HandlerServices = { navigate: async () => {}, currentPath: () => '/', refresh: () => {} }
const handler = vi.fn(async () => ({ screenId: 'demo', navigated: true, dataLoaded: true }))
const registry = {
  'demo.open': defineAction({ handlerName: 'openDemoHandler', payload: z.strictObject({ id: z.number() }), handler }),
  'demo.update': defineAction({ handlerName: 'updateDemoHandler', payload: z.strictObject({}), handler }),
  'demo.fail': defineAction({
    handlerName: 'failDemoHandler',
    payload: z.strictObject({}),
    handler: async () => {
      throw new ActionError('data_load_failed', 'Yüklenemedi', { screenId: 'demo', navigated: true, dataLoaded: false })
    },
  }),
}
const action = (type: string, payload: object = {}, version = 1) => ({ id: 'a1', version, type, payload })
const version = () => useScreenContext.getState().version
const run = (actions: unknown[], options = {}) => dispatchActions(actions, { registry, services, ...options })

beforeEach(() => {
  handler.mockClear()
  useUnsavedChanges.setState({ dirty: false })
})

describe('contract', () => {
  it('has a registered handler and a valid payload schema for every backend action', () => {
    for (const sample of contractSamples) {
      expect(uiActionSchema.safeParse(sample).success, sample.type).toBe(true)
      const registered = actionRegistry[sample.type]
      expect(registered, sample.type).toBeDefined()
      expect(registered.prepare(sample.payload), sample.type).not.toBeNull()
    }
    expect(Object.keys(actionRegistry).toSorted()).toEqual(contractSamples.map((s) => s.type).toSorted())
  })

  it('accepts the pending command the backend produces', () => {
    expect(pendingCommandSchema.parse(pendingCommandSample)).toEqual(pendingCommandSample)
  })

  it('rejects payload fields the schema does not know', () => {
    expect(actionRegistry['orders.list.open'].prepare({ url: 'https://example.com' })).toBeNull()
    expect(actionRegistry['orders.list.open'].prepare({ status: 'archived' })).toBeNull()
    expect(actionRegistry['orders.detail.open'].prepare({ orderId: '1', orderNumber: 'ORD-1' })).toBeNull()
  })
})

describe('dispatchActions', () => {
  it('runs a registered action and reports the handler', async () => {
    const [result] = await run([action('demo.open', { id: 1 })])
    expect(result).toMatchObject({ actionId: 'a1', status: 'succeeded', handler: 'openDemoHandler', error: null })
  })

  it.each([
    ['unknown_action', action('demo.unknown')],
    ['unknown_action', action('constructor')],
    ['unsupported_version', action('demo.open', { id: 1 }, 2)],
    ['invalid_payload', action('demo.open', { id: 'x' })],
    ['invalid_action', { type: 'demo.open' }],
    ['invalid_action', null],
  ])('rejects with %s', async (code, raw) => {
    const [result] = await run([raw])
    expect(result.status).toBe('rejected')
    expect(result.error?.code).toBe(code)
    expect(handler).not.toHaveBeenCalled()
  })

  it('rejects context-bound actions when the screen has changed', async () => {
    const [stale] = await run([{ ...action('demo.update'), expectedContextVersion: version() - 1 }])
    expect(stale.error?.code).toBe('stale_context')
    const [current] = await run([{ ...action('demo.update'), expectedContextVersion: version() }])
    expect(current.status).toBe('succeeded')
    const [independent] = await run([action('demo.open', { id: 1 })])
    expect(independent.status).toBe('succeeded')
  })

  it('asks before discarding unsaved changes', async () => {
    useUnsavedChanges.setState({ dirty: true })
    const [blocked] = await run([action('demo.open', { id: 1 })])
    expect(blocked.status).toBe('needs_confirmation')
    expect(useUnsavedChanges.getState().dirty).toBe(true)

    const [confirmed] = await run([action('demo.open', { id: 1 })], { discardUnsavedChanges: true })
    expect(confirmed.status).toBe('succeeded')
  })

  it('keeps navigation and data loading apart, and skips what follows a failure', async () => {
    const [failed, skipped] = await run([action('demo.fail'), action('demo.open', { id: 1 })])
    expect(failed).toMatchObject({ status: 'failed', result: { navigated: true, dataLoaded: false } })
    expect(skipped.status).toBe('skipped')
    expect(handler).not.toHaveBeenCalled()
  })
})

describe('screen context version', () => {
  it('changes with filters but not when data reloads', () => {
    const screen = { screenId: 'x', filters: { a: 1 }, selectedEntity: null, dataStatus: 'loaded' as const, settledAt: 1, recordCount: 1 }
    const { publish } = useScreenContext.getState()
    publish(screen)
    const before = version()
    publish({ ...screen, dataStatus: 'loading', settledAt: 2 })
    expect(version()).toBe(before)
    publish({ ...screen, filters: { a: 2 } })
    expect(version()).toBe(before + 1)
  })
})

it('merges filter changes into the current filters', () => {
  expect(mergeFilters({ status: 'cancelled', customerName: 'x' }, { createdOn: 'today', customerName: null })).toEqual({
    status: 'cancelled',
    createdOn: 'today',
  })
})
