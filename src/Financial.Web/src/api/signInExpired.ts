import { createSignal } from './signal'

export const { listen: onSignInExpiredChange, report: reportSignInExpired } = createSignal<boolean>()
