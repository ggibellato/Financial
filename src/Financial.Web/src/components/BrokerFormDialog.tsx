import { useState } from 'react'
import { Checkbox, Field, InfoLabel, Input, Select } from '@fluentui/react-components'
import type { LabelProps } from '@fluentui/react-components'
import type { BrokerDto, CostBasisMethod } from '../api/types'
import EntityFormDialog from './EntityFormDialog'
import CnpjField from './CnpjField'
import WarningField from './WarningField'
import { useDialogSubmit } from '../hooks/useDialogSubmit'
import { useEntityForm } from '../hooks/useEntityForm'
import { useDuplicateNameField } from '../hooks/useDuplicateNameField'
import { COST_BASIS_METHODS, COST_BASIS_METHOD_LABELS } from '../utils/costBasisMethod'
import { CURRENCIES } from '../utils/currency'
import { cnpjDigits, cnpjError, formatCnpj } from '../utils/cnpj'

const LEGAL_IDENTITY_REMOVAL_WARNING = 'The legal name and CNPJ will be removed when you save.'
const TITHE_REMOVAL_WARNING = 'This broker will no longer be included in the tithe when you save.'

const LEGAL_IDENTITY_CURRENCY = 'BRL'
const TITHE_CURRENCY = 'GBP'
const MAX_LEGAL_NAME_LENGTH = 120
const LEGAL_NAME_HINT = "The broker's registered name, as written in the IRPF declaration, for example XP INVESTIMENTOS CCTVM S/A."
const CNPJ_HINT = "The broker's CNPJ, written after its legal name in the IRPF Bens e Direitos text."

export interface BrokerFormValues {
  name: string
  currency: string
  costBasisMethod: CostBasisMethod
  legalName: string | null
  cnpj: string | null
  includeInTithe: boolean
}

interface BrokerFormDialogProps {
  broker: BrokerDto | null
  onCancel: () => void
  onSubmit: (values: BrokerFormValues) => Promise<unknown>
}

export default function BrokerFormDialog({ broker, onCancel, onSubmit }: BrokerFormDialogProps) {
  const isEditing = broker !== null
  const [name, setName] = useState(broker?.name ?? '')
  const [currency, setCurrency] = useState<string>(broker?.currency ?? CURRENCIES[0])
  const [costBasisMethod, setCostBasisMethod] = useState<CostBasisMethod>(broker?.costBasisMethod ?? 'AverageCost')
  const [legalName, setLegalName] = useState(broker?.legalName ?? '')
  const [cnpj, setCnpj] = useState(formatCnpj(broker?.cnpj ?? ''))
  const [includeInTithe, setIncludeInTithe] = useState(broker?.includeInTithe ?? false)
  const { isSaving, error, failure, submit } = useDialogSubmit('The broker could not be saved.')
  const showsLegalIdentity = currency === LEGAL_IDENTITY_CURRENCY
  const typedLegalName = legalName.trim()
  const typedCnpj = cnpjDigits(cnpj)
  const legalNameValue = showsLegalIdentity ? typedLegalName : ''
  const cnpjValue = showsLegalIdentity ? typedCnpj : ''
  const showsTithe = currency === TITHE_CURRENCY
  const includeInTitheValue = showsTithe && includeInTithe
  const form = useEntityForm({
    name,
    currency,
    costBasisMethod,
    legalName: legalNameValue,
    cnpj: cnpjValue,
    includeInTithe: includeInTitheValue,
  })

  const trimmedName = name.trim()
  const { nameRef, nameError, summaryError } = useDuplicateNameField(failure, error, trimmedName)
  const validationMessage = trimmedName.length === 0 ? 'Name is required.' : ''
  const nameMessage = form.shown(validationMessage) || nameError
  const legalNameValidationMessage =
    legalNameValue.length > MAX_LEGAL_NAME_LENGTH ? `Legal name must be ${MAX_LEGAL_NAME_LENGTH} characters or fewer.` : ''
  const cnpjValidationMessage = cnpjError(cnpjValue)
  const legalIdentityWarning =
    !showsLegalIdentity && (typedLegalName.length > 0 || typedCnpj.length > 0) ? LEGAL_IDENTITY_REMOVAL_WARNING : undefined
  const titheWarning = !showsTithe && includeInTithe ? TITHE_REMOVAL_WARNING : undefined
  const currencyWarning = [legalIdentityWarning, titheWarning].filter(Boolean).join(' ') || undefined
  const canSubmit = validationMessage.length === 0 && legalNameValidationMessage.length === 0 && cnpjValidationMessage.length === 0

  const handleSubmit = () => {
    form.revealValidation()
    if (!canSubmit) return
    void submit(() =>
      onSubmit({
        name: trimmedName,
        currency,
        costBasisMethod,
        legalName: legalNameValue || null,
        cnpj: cnpjValue || null,
        includeInTithe: includeInTitheValue,
      }),
    )
  }

  return (
    <EntityFormDialog
      title={isEditing ? 'Edit broker' : 'New broker'}
      saveLabel={isEditing ? 'Save' : 'Add broker'}
      error={summaryError}
      isSaving={isSaving}
      isDirty={form.isDirty}
      onSave={handleSubmit}
      onCancel={onCancel}
    >
      <Field
        label="Name"
        required
        validationState={nameMessage ? 'error' : 'none'}
        validationMessage={nameMessage}
      >
        <Input ref={nameRef} value={name} onChange={(e) => setName(e.target.value)} />
      </Field>

      <WarningField label="Currency" required warning={currencyWarning}>
        <Select value={currency} onChange={(e) => setCurrency(e.target.value)}>
          {CURRENCIES.map((c) => (
            <option key={c} value={c}>
              {c}
            </option>
          ))}
        </Select>
      </WarningField>

      <Field
        label={{
          children: (_: unknown, props: LabelProps) => (
            <InfoLabel
              {...props}
              info="Changing this for an existing broker recalculates the realised gains of every sale under it."
            >
              Cost basis method
            </InfoLabel>
          ),
        }}
        required
      >
        <Select
          value={costBasisMethod}
          onChange={(e) => setCostBasisMethod(e.target.value as CostBasisMethod)}
        >
          {COST_BASIS_METHODS.map((method) => (
            <option key={method} value={method}>
              {COST_BASIS_METHOD_LABELS[method]}
            </option>
          ))}
        </Select>
      </Field>

      {showsTithe && (
        <Checkbox
          label="Include in tithe"
          checked={includeInTithe}
          onChange={(_, data) => setIncludeInTithe(data.checked === true)}
        />
      )}

      {showsLegalIdentity && (
        <>
          <Field
            label={{
              children: (_: unknown, props: LabelProps) => (
                <InfoLabel {...props} info={LEGAL_NAME_HINT}>
                  Legal name
                </InfoLabel>
              ),
            }}
            {...form.fieldValidation(legalNameValidationMessage, 'legalName')}
          >
            <Input
              value={legalName}
              autoComplete="off"
              onChange={(e) => setLegalName(e.target.value)}
              onBlur={() => form.revealField('legalName')}
            />
          </Field>

          <CnpjField
            value={cnpj}
            info={CNPJ_HINT}
            {...form.fieldValidation(cnpjValidationMessage, 'cnpj')}
            onChange={setCnpj}
            onBlur={() => form.revealField('cnpj')}
          />
        </>
      )}
    </EntityFormDialog>
  )
}
