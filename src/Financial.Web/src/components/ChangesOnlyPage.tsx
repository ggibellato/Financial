import { Link } from 'react-router-dom'
import { useIsPublicReadOnly } from '../context/AccessContext'
import PlainPage from './PlainPage'

export default function ChangesOnlyPage() {
  const isPublicReadOnly = useIsPublicReadOnly()
  return (
    <PlainPage
      title="This page is only for changing data."
      text={isPublicReadOnly ? 'Saving from the public address is turned off.' : 'Your access is read-only.'}
    >
      <Link to="/investments/dashboard">Go to the dashboard</Link>
    </PlainPage>
  )
}
