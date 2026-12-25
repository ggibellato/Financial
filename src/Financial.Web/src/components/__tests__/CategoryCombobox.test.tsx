import { fireEvent, render, screen } from '../../test/renderWithFluent'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import CategoryCombobox from '../CategoryCombobox'
import { category } from '../../test/category'
import { categoryCombobox, chooseCategory, comboboxOptionNames } from '../../test-utils/categoryCombobox'

const CATEGORIES = [
  category('gleison', 'Gleison'),
  category('clothes', 'Clothes', { parentId: 'gleison', path: 'Gleison › Clothes', depth: 1 }),
  category('sport', 'Sportswear', { parentId: 'clothes', path: 'Gleison › Clothes › Sportswear', depth: 2 }),
  category('mercado', 'Mercado'),
]
const RETIRED = category('ariana-clothes', 'Clothes', { path: 'Ariana › Clothes', depth: 1, active: false })

const shownOptions = () => screen.queryAllByRole('option').map((option) => option.textContent)

function renderCombobox(value = '', savedCategory?: typeof RETIRED) {
  const onChange = vi.fn()
  render(<CategoryCombobox categories={CATEGORIES} savedCategory={savedCategory} value={value} placeholder="Select category…" onChange={onChange} />)
  return { onChange }
}

describe('CategoryCombobox', () => {
  it('[AC P75-F04-category-pickers-with-paths-01] lists every category by its full path in tree order', () => {
    renderCombobox()

    expect(comboboxOptionNames()).toEqual(['Gleison', 'Gleison › Clothes', 'Gleison › Clothes › Sportswear', 'Mercado'])
  })

  it('shows the chosen category by its path, with the path as the title', () => {
    renderCombobox('sport')

    expect(categoryCombobox()).toHaveValue('Gleison › Clothes › Sportswear')
    expect(categoryCombobox()).toHaveAttribute('title', 'Gleison › Clothes › Sportswear')
  })

  it('reports the category picked from the list', () => {
    const { onChange } = renderCombobox('mercado')

    chooseCategory('Gleison › Clothes')

    expect(onChange).toHaveBeenLastCalledWith('clothes')
  })

  it('[AC P75-F04-category-pickers-with-paths-02] narrows the list to the paths holding every typed word', async () => {
    renderCombobox()

    await userEvent.click(categoryCombobox())
    fireEvent.change(categoryCombobox(), { target: { value: 'gle sport' } })

    expect(shownOptions()).toEqual(['Gleison › Clothes › Sportswear'])
  })

  it('[AC P75-F04-category-pickers-with-paths-02] says no categories match when nothing does, and cannot pick it', async () => {
    const { onChange } = renderCombobox('mercado')

    await userEvent.click(categoryCombobox())
    fireEvent.change(categoryCombobox(), { target: { value: 'holiday' } })
    await userEvent.click(screen.getByRole('option', { name: 'No categories match' }))

    expect(screen.getByRole('option', { name: 'No categories match' })).toHaveAttribute('aria-disabled', 'true')
    expect(onChange).not.toHaveBeenCalled()
  })

  it.each([
    ['the field', () => categoryCombobox()],
    ['its chevron', () => screen.getByRole('button', { name: /Open/ })],
  ])('replaces the chosen path with what is typed after a click on %s', async (_, target) => {
    renderCombobox('mercado')

    await userEvent.click(target())
    await userEvent.keyboard('sport')

    expect(categoryCombobox()).toHaveValue('sport')
    expect(shownOptions()).toEqual(['Gleison › Clothes › Sportswear'])
  })

  it('replaces the chosen path when typing starts again from the keyboard', async () => {
    renderCombobox('mercado')

    await userEvent.click(categoryCombobox())
    await userEvent.keyboard('{Escape}sport')

    expect(categoryCombobox()).toHaveValue('sport')
  })

  it('says there are no active categories when none is offered', () => {
    render(<CategoryCombobox categories={[]} value="" onChange={vi.fn()} />)

    expect(comboboxOptionNames()).toEqual(['No active categories'])
  })

  it('puts the chosen path back when the field is left after typing', async () => {
    renderCombobox('mercado')

    await userEvent.click(categoryCombobox())
    fireEvent.change(categoryCombobox(), { target: { value: 'gle' } })
    fireEvent.blur(categoryCombobox())

    expect(categoryCombobox()).toHaveValue('Mercado')
  })

  it('[AC P75-F04-category-pickers-with-paths-08] keeps a saved category it no longer offers, marked as no longer available', () => {
    renderCombobox(RETIRED.id, RETIRED)

    expect(categoryCombobox()).toHaveValue('Ariana › Clothes (no longer available)')
    expect(comboboxOptionNames()[0]).toBe('Ariana › Clothes (no longer available)')
  })

  it('[AC P75-F04-category-pickers-with-paths-09] moves through the options with the arrow keys and picks one with Enter', async () => {
    const { onChange } = renderCombobox()

    categoryCombobox().focus()
    await userEvent.keyboard('{ArrowDown}{ArrowDown}{ArrowDown}{Enter}')

    expect(onChange).toHaveBeenLastCalledWith('sport')
  })

  it('[AC P75-F04-category-pickers-with-paths-09] names the field by its label and each option by its path', async () => {
    renderCombobox()

    await userEvent.click(screen.getByRole('combobox', { name: 'Category' }))

    expect(screen.getByRole('option', { name: 'Gleison › Clothes › Sportswear' })).toBeInTheDocument()
  })
})
