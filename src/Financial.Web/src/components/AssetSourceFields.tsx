import { Field, Select } from '@fluentui/react-components'
import type { AssetLineSource } from '../hooks/useAssetLineSource'
import { inactiveMarked } from '../utils/selectableBanks'
import CheckboxGroupField from './CheckboxGroupField'

interface AssetSourceFieldsProps {
  source: AssetLineSource
  portfoliosMessage: string
}

export default function AssetSourceFields({ source, portfoliosMessage }: AssetSourceFieldsProps) {
  const { accounts, brokers, portfolios } = source
  if (accounts.length + brokers.length === 0) return null

  return (
    <>
      <Field label="Suggest value from">
        <Select value={source.selected} onChange={(e) => source.choose(e.target.value)}>
          <option value="">None</option>
          {accounts.length > 0 && (
            <optgroup label="Accounts">
              {accounts.map((account) => (
                <option key={account.id} value={account.id}>
                  {inactiveMarked(account)}
                </option>
              ))}
            </optgroup>
          )}
          {brokers.length > 0 && (
            <optgroup label="Brokers">
              {brokers.map(({ value, source: { label } }) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </optgroup>
          )}
        </Select>
      </Field>

      {portfolios.length > 0 && (
        <CheckboxGroupField
          label="Portfolios"
          hint="The suggestion adds up the ticked portfolios. Tick at least one."
          options={portfolios}
          selected={source.tickedPortfolios}
          message={portfoliosMessage}
          onToggle={source.togglePortfolio}
        />
      )}
    </>
  )
}
