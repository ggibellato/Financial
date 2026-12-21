import { useRef, useState } from 'react'
import { Combobox, Field, Option, type FieldProps } from '@fluentui/react-components'
import type { CategoryDto } from '../api/types'
import { matchesCategoryQuery } from '../utils/categoryTree'

const NO_MATCH = 'No categories match'
const NO_MATCH_VALUE = '__no-category-match__'
const POINTER_OPEN_EVENTS = ['click', 'mousedown']

interface CategoryOption {
  id: string
  text: string
}

interface CategoryComboboxProps {
  label?: FieldProps['label']
  hint?: FieldProps['hint']
  required?: boolean
  validation?: Pick<FieldProps, 'validationState' | 'validationMessage'>
  categories: CategoryDto[]
  savedCategory?: CategoryDto
  value: string
  placeholder?: string
  disabled?: boolean
  onChange: (categoryId: string) => void
}

function savedCategoryText(category: CategoryDto): string {
  return `${category.path} (no longer available)`
}

function categoryOptions(categories: CategoryDto[], savedCategory: CategoryDto | undefined): CategoryOption[] {
  const offered = categories.map((category) => ({ id: category.id, text: category.path }))
  return savedCategory ? [{ id: savedCategory.id, text: savedCategoryText(savedCategory) }, ...offered] : offered
}

export default function CategoryCombobox({
  label = 'Category',
  hint,
  required = true,
  validation,
  categories,
  savedCategory,
  value,
  placeholder,
  disabled,
  onChange,
}: CategoryComboboxProps) {
  const inputRef = useRef<HTMLInputElement>(null)
  const [query, setQuery] = useState<string | null>(null)
  const options = categoryOptions(categories, savedCategory)
  const selectedText = options.find((option) => option.id === value)?.text ?? ''
  const shownOptions = query === null ? options : options.filter((option) => matchesCategoryQuery(option.text, query))

  return (
    <Field label={label} hint={hint} required={required} {...validation}>
      <Combobox
        ref={inputRef}
        value={query ?? selectedText}
        title={selectedText || undefined}
        selectedOptions={value ? [value] : []}
        placeholder={placeholder}
        disabled={disabled}
        onChange={(event) => setQuery(event.target.value)}
        onOpenChange={(event, data) => {
          if (!data.open) setQuery(null)
          else if (POINTER_OPEN_EVENTS.includes(event.type)) inputRef.current?.select()
        }}
        onBlur={() => setQuery(null)}
        onOptionSelect={(_event, data) => {
          if (data.optionValue === undefined || data.optionValue === NO_MATCH_VALUE) return
          setQuery(null)
          onChange(data.optionValue)
        }}
      >
        {shownOptions.length === 0 ? (
          <Option value={NO_MATCH_VALUE} disabled>
            {NO_MATCH}
          </Option>
        ) : (
          shownOptions.map((option) => (
            <Option key={option.id} value={option.id}>
              {option.text}
            </Option>
          ))
        )}
      </Combobox>
    </Field>
  )
}
