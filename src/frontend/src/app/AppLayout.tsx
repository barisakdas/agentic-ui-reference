import { useEffect } from 'react'
import { NavLink, Outlet, useBlocker } from 'react-router'
import { useUnsavedChanges } from '../agentic-ui/context/formState'
import { Button } from '../components/ui'
import { AssistantPanel } from '../features/assistant/AssistantPanel'
import { useAssistantSettings } from '../features/assistant/assistant'

const links = [
  { to: '/', label: 'Panel' },
  { to: '/orders', label: 'Siparişler' },
  { to: '/products', label: 'Ürünler' },
]

export function AppLayout() {
  const { panelOpen, setPanelOpen } = useAssistantSettings()

  return (
    <div className="flex h-dvh bg-slate-50 text-slate-900">
      <nav aria-label="Ana menü" className="w-44 shrink-0 border-r border-slate-200 bg-white p-3">
        <p className="px-2.5 pt-1 pb-4 text-sm font-semibold">Sipariş Yönetimi</p>
        <ul className="space-y-1">
          {links.map(({ to, label }) => (
            <li key={to}>
              <NavLink
                to={to}
                end={to === '/'}
                className={({ isActive }) =>
                  `block rounded-md px-2.5 py-1.5 text-sm ${isActive ? 'bg-blue-50 font-medium text-blue-800' : 'text-slate-700 hover:bg-slate-100'}`
                }
              >
                {label}
              </NavLink>
            </li>
          ))}
        </ul>
      </nav>

      {/* The workspace is a flex item, so it shrinks when the assistant panel opens. */}
      <main className="min-w-0 flex-1 overflow-y-auto p-6">
        <Outlet />
      </main>

      {panelOpen ? (
        <AssistantPanel />
      ) : (
        <div className="shrink-0 border-l border-slate-200 bg-white p-2">
          <Button onClick={() => setPanelOpen(true)}>AI Assistant</Button>
        </div>
      )}
      <UnsavedChangesDialog />
    </div>
  )
}

/** Guards navigation by the user. Navigation by the agent is checked earlier, in the dispatcher. */
function UnsavedChangesDialog() {
  const blocker = useBlocker(
    ({ currentLocation, nextLocation }) =>
      useUnsavedChanges.getState().dirty && currentLocation.pathname !== nextLocation.pathname,
  )

  useEffect(() => {
    const warn = (event: BeforeUnloadEvent) => {
      if (useUnsavedChanges.getState().dirty) event.preventDefault()
    }
    window.addEventListener('beforeunload', warn)
    return () => window.removeEventListener('beforeunload', warn)
  }, [])

  if (blocker.state !== 'blocked') return null
  return (
    <div className="fixed inset-0 z-10 grid place-items-center bg-slate-900/40">
      <div role="alertdialog" aria-modal="true" aria-labelledby="unsaved-title" className="w-96 rounded-lg bg-white p-5">
        <h2 id="unsaved-title" className="font-semibold">Kaydedilmemiş değişiklikler var</h2>
        <p className="mt-2 text-sm text-slate-600">Bu ekrandan ayrılırsan formdaki değişiklikler silinir.</p>
        <div className="mt-4 flex justify-end gap-2">
          <Button autoFocus onClick={() => blocker.reset()}>Formda kal</Button>
          <Button variant="primary" onClick={() => blocker.proceed()}>Değişiklikleri at</Button>
        </div>
      </div>
    </div>
  )
}
