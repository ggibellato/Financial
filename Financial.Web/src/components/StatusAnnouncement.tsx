import { useVisuallyHiddenStyles } from '../styles/visuallyHidden'

export default function StatusAnnouncement({ message }: { message: string | undefined }) {
  const hidden = useVisuallyHiddenStyles()

  return (
    <span role="status" className={hidden.visuallyHidden}>
      {message}
    </span>
  )
}
