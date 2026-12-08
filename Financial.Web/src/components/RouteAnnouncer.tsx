import { useEffect } from 'react'
import { useLocation } from 'react-router-dom'
import { findNavLocation } from '../navigation/navTree'
import StatusAnnouncement from './StatusAnnouncement'

const APP_NAME = 'Financial'

export default function RouteAnnouncer() {
  const { pathname } = useLocation()
  const navLocation = findNavLocation(pathname)
  const pageTitle = navLocation ? (navLocation.detail ?? navLocation.page).label : undefined
  const documentTitle = navLocation
    ? [pageTitle, ...[...navLocation.trail].reverse(), APP_NAME].join(' - ')
    : APP_NAME

  useEffect(() => {
    document.title = documentTitle
  }, [documentTitle])

  return <StatusAnnouncement message={pageTitle} />
}
