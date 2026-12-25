import { describe, expect, it } from 'vitest'
import { account, cardAccount, potsAccount } from '../../test/account'
import { accountCategoryIds, defaultExpenseCategoryId, eligibleWithdrawalCategories } from '../withdrawalExpenseCategories'
import { category } from '../../test/category'

describe('accountCategoryIds', () => {
  it("collects any account's category, as the server's withdrawal rule refuses", () => {
    const result = accountCategoryIds([
      potsAccount({ id: 'p1', name: 'Reserva', categoryId: '4' }),
      account({ id: 'b1', name: 'Barclays', categoryId: '8' }),
      cardAccount({ id: 'c1', name: 'Amex' }),
    ])

    expect(result).toEqual(['4', '8'])
  })
})

describe('eligibleWithdrawalCategories', () => {
  it('[AC P75-F04-category-pickers-with-paths-04] leaves out Investment, every Pots account category and all their sub-levels', () => {
    const result = eligibleWithdrawalCategories(
      [
        category('1', 'Saude'),
        category('3', 'Investimento', { isInvestment: true }),
        category('3a', 'Funds', { parentId: '3', path: 'Investimento › Funds', depth: 1, isInvestment: true }),
        category('4', 'Reserva'),
        category('4a', 'Emergency', { parentId: '4', path: 'Reserva › Emergency', depth: 1 }),
        category('4b', 'Car', { parentId: '4a', path: 'Reserva › Emergency › Car', depth: 2 }),
        category('5', 'Mercado'),
        category('5a', 'Lidl', { parentId: '5', path: 'Mercado › Lidl', depth: 1 }),
        category('6', 'Holidays'),
      ],
      ['4', '6'],
    )

    expect(result.map((c) => c.id)).toEqual(['1', '5', '5a'])
  })

  it('[AC P60-F09-pots-template-and-reserva-migration-04] excludes by id after a rename, and offers a category named Reserva that no Pots account uses', () => {
    const result = eligibleWithdrawalCategories([category('4', 'Savings'), category('7', 'Reserva')], ['4'])

    expect(result.map((c) => c.name)).toEqual(['Reserva'])
  })
})

describe('defaultExpenseCategoryId', () => {
  const eligible = [category('1', 'Ariana'), category('2', 'Saude')]

  it('matches the bucket name case-insensitively', () => {
    expect(defaultExpenseCategoryId(eligible, 'ARIANA')).toBe('1')
  })

  it('[AC P75-F04-category-pickers-with-paths-05] takes the same-named category nearest the top level', () => {
    const tree = [
      category('g', 'Gleison'),
      category('gv', 'Viagem', { parentId: 'g', path: 'Gleison › Viagem', depth: 1 }),
      category('v', 'Viagem'),
      category('a', 'Ariana'),
      category('av', 'Viagem', { parentId: 'a', path: 'Ariana › Viagem', depth: 1 }),
    ]

    expect(defaultExpenseCategoryId(tree, 'Viagem')).toBe('v')
    expect(defaultExpenseCategoryId(tree.filter((c) => c.id !== 'v'), 'Viagem')).toBe('gv')
  })

  it('returns an empty id when no category matches', () => {
    expect(defaultExpenseCategoryId(eligible, 'HouseTreats')).toBe('')
  })
})
