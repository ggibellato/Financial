import { Link } from 'react-router-dom'
import PlainPage from './PlainPage'

export default function ChangesOnlyPage() {
  return (
    <PlainPage title="This page is only for changing data." text="Your access is read-only.">
      <Link to="/investments/dashboard">Go to the dashboard</Link>
    </PlainPage>
  )
}
