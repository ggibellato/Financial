import { Badge } from '@fluentui/react-components'
import { useIsPublicReadOnly } from '../context/AccessContext'

export default function ReadOnlyLabel() {
  const isPublicReadOnly = useIsPublicReadOnly()
  return (
    <Badge appearance="outline" color="informative" size="large">
      {isPublicReadOnly ? 'Read only: public address' : 'Read only'}
    </Badge>
  )
}
