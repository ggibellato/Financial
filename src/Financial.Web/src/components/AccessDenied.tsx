import PlainPage from './PlainPage'

export default function AccessDenied({ email }: { email?: string }) {
  return <PlainPage isAlert title="This account can't open this app." text={email && `You are signed in as ${email}.`} />
}
