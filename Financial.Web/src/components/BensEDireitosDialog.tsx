import { useEffect, useRef, useState, type ReactElement } from 'react'
import {
  Button,
  Dialog,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  Field,
  Input,
  MessageBar,
  MessageBarBody,
  Spinner,
  Text,
  Textarea,
  makeStyles,
  tokens,
} from '@fluentui/react-components'
import type { BensEDireitosRequest } from '../api/financialApiClient'
import type { BensEDireitosDto, FundPositionOnDateDto } from '../api/types'
import { useBensEDireitos } from '../hooks/useBensEDireitos'
import { formatCnpj } from '../utils/cnpj'
import { formatBrazilianCurrency, formatBrazilianNumber } from '../utils/formatters'
import CopyButton from './CopyButton'
import ErrorState from './ErrorState'
import { useFormPanelStyles } from './formPanelStyles'

const IRPF_GROUP = 'Grupo 07 – Código 03'
const LOADING_LABEL = 'Building the text…'

const useStyles = makeStyles({
  surface: {
    maxWidth: '720px',
  },
  content: {
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalM,
    containerType: 'inline-size',
  },
  copyRow: {
    display: 'grid',
    gridTemplateColumns: 'minmax(0, 1fr) auto',
    columnGap: tokens.spacingHorizontalS,
    alignItems: 'end',
    '@container (width < 30rem)': {
      gridTemplateColumns: '1fr',
      rowGap: tokens.spacingVerticalS,
      '& > .fui-Button': {
        justifySelf: 'start',
      },
    },
  },
  warnings: {
    margin: 0,
    paddingLeft: tokens.spacingHorizontalL,
  },
})

interface BensEDireitosDialogProps {
  request: BensEDireitosRequest
  rowLabel: string
  onClose: () => void
}

export default function BensEDireitosDialog({ request, rowLabel, onClose }: BensEDireitosDialogProps) {
  const styles = useStyles()
  const formStyles = useFormPanelStyles()
  const titleRef = useRef<HTMLHeadingElement>(null)
  const [opener] = useState(() => document.activeElement as HTMLElement | null)
  const { isLoading, data, error, retry } = useBensEDireitos(request)

  useEffect(() => {
    titleRef.current?.focus()
    return () => {
      if (opener?.isConnected) opener.focus()
    }
  }, [opener])

  return (
    <Dialog open onOpenChange={(_, state) => { if (!state.open) onClose() }}>
      <DialogSurface aria-describedby={undefined} className={styles.surface}>
        <DialogBody>
          <DialogTitle as="h2" ref={titleRef} tabIndex={-1}>
            Bens e Direitos – {data?.ticker ?? rowLabel}
          </DialogTitle>
          <DialogContent className={styles.content}>
            <Text>{IRPF_GROUP}</Text>
            <DialogBodyContent isLoading={isLoading} data={data} error={error} retry={retry} taxYear={request.taxYear} />
          </DialogContent>
          <div className={formStyles.actions}>
            <Button appearance="secondary" onClick={onClose}>
              Close
            </Button>
          </div>
        </DialogBody>
      </DialogSurface>
    </Dialog>
  )
}

interface DialogBodyContentProps {
  isLoading: boolean
  data: BensEDireitosDto | null
  error: string | null
  retry: () => void
  taxYear: string
}

function DialogBodyContent({ isLoading, data, error, retry, taxYear }: DialogBodyContentProps) {
  if (error) return <ErrorState message={error} onRetry={retry} />
  if (isLoading || !data) {
    return (
      <div role="status">
        <Spinner label={LOADING_LABEL} />
      </div>
    )
  }

  if (data.message) {
    return (
      <MessageBar intent="info">
        <MessageBarBody>{data.message}</MessageBarBody>
      </MessageBar>
    )
  }

  return <BensEDireitosValues data={data} taxYear={taxYear} />
}

function BensEDireitosValues({ data, taxYear }: { data: BensEDireitosDto; taxYear: string }) {
  const styles = useStyles()
  const fundCnpj = formatCnpj(data.fundCnpj ?? '')

  return (
    <>
      {data.warnings.length > 0 && (
        <MessageBar intent="warning">
          <MessageBarBody>
            <ul className={styles.warnings}>
              {data.warnings.map((warning) => (
                <li key={warning}>{warning}</li>
              ))}
            </ul>
          </MessageBarBody>
        </MessageBar>
      )}
      <CopyRow label="Fund CNPJ" value={fundCnpj} copyName="Copy fund CNPJ">
        <Input readOnly value={fundCnpj} />
      </CopyRow>
      <CopyRow label="Discriminação" value={data.text ?? ''} copyName="Copy Discriminação">
        <Textarea readOnly resize="vertical" rows={5} value={data.text ?? ''} />
      </CopyRow>
      <SituationRow position={data.previousYearEnd} year={Number(taxYear) - 1} />
      <SituationRow position={data.yearEnd} year={Number(taxYear)} />
      {data.combinedAssets.length > 1 && <Text>Combined: {data.combinedAssets.join(', ')}</Text>}
    </>
  )
}

function SituationRow({ position, year }: { position: FundPositionOnDateDto | null; year: number }) {
  const situationValue = position?.situationValue ?? 0
  const date = `31/12/${year}`

  return (
    <CopyRow label={`Situação em ${date}`} value={formatBrazilianNumber(situationValue)} copyName={`Copy value for ${date}`}>
      <Input readOnly value={formatBrazilianCurrency(situationValue)} />
    </CopyRow>
  )
}

interface CopyRowProps {
  label: string
  value: string
  copyName: string
  children: ReactElement
}

function CopyRow({ label, value, copyName, children }: CopyRowProps) {
  const styles = useStyles()

  return (
    <div className={styles.copyRow}>
      <Field label={label}>{children}</Field>
      <CopyButton value={value} accessibleName={copyName} />
    </div>
  )
}
