import { useEffect } from 'react'
import { NavLink, Outlet, useBlocker } from 'react-router'
import { useUnsavedChanges } from '../agentic-ui/context/formState'
import { Icon } from '../components/Icon'
import { Button } from '../components/ui'
import { AssistantPanel } from '../features/assistant/AssistantPanel'
import { useAssistantSettings } from '../features/assistant/assistant'

const links = [
  { to: '/', label: 'Panel', icon: 'dashboard' },
  { to: '/orders', label: 'Siparişler', icon: 'orders' },
  { to: '/products', label: 'Ürünler', icon: 'products' },
] as const

export function AppLayout() {
  const { panelOpen, setPanelOpen } = useAssistantSettings()

  return (
    <div className="flex h-dvh bg-slate-50 text-slate-900 max-md:flex-col">
      <nav aria-label="Ana menü" className="shrink-0 bg-navy-900 p-2 text-slate-300 md:p-3 xl:w-52">
        <p className="px-2.5 pt-1 pb-5 text-sm font-semibold text-white max-xl:hidden">Sipariş Yönetimi</p>
        <ul className="flex gap-1 md:flex-col">
          {links.map(({ to, label, icon }) => (
            <li key={to}>
              <NavLink
                to={to}
                end={to === '/'}
                className={({ isActive }) =>
                  `flex items-center gap-2.5 rounded-md p-2.5 text-sm focus-visible:outline-2 focus-visible:outline-white xl:py-2 ${isActive ? 'bg-navy-700 font-medium text-white' : 'hover:bg-navy-800 hover:text-white'}`
                }
              >
                <Icon name={icon} />
                <span className="md:max-xl:sr-only">{label}</span>
              </NavLink>
            </li>
          ))}
        </ul>
      </nav>

      {/* The workspace is a flex item, so it shrinks when the assistant panel opens. */}
      <main className="min-w-0 flex-1 overflow-y-auto p-4 md:p-6">
        <Outlet />
      </main>

      {panelOpen ? (
        <AssistantPanel />
      ) : (
        <div className="shrink-0 border-slate-200 bg-white p-2 max-md:border-t md:border-l">
          <Button className="flex items-center gap-2" onClick={() => setPanelOpen(true)}>
            <Icon name="assistant" className="size-4 text-accent-700" />
            AI Assistant
          </Button>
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
      <div role="alertdialog" aria-modal="true" aria-labelledby="unsaved-title" className="w-96 max-w-[calc(100%-2rem)] rounded-lg bg-white p-5 shadow-xl">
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
