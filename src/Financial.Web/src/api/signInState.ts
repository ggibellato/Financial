type SignInListener = (isExpired: boolean) => void

const listeners = new Set<SignInListener>()

export function onSignInChange(listener: SignInListener): () => void {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

export function reportSignIn(isExpired: boolean): void {
  listeners.forEach((listener) => listener(isExpired))
}
