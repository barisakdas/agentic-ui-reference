import { Link } from 'react-router'
import { usePublishScreenContext } from '../agentic-ui/context/screenContext'
import { PageHeader } from '../components/ui'

export function NotFoundPage() {
  usePublishScreenContext({ screenId: 'not-found' })
  return (
    <>
      <PageHeader title="Sayfa bulunamadı" />
      <Link className="text-sm text-accent-700 underline" to="/">Panele dön</Link>
    </>
  )
}
