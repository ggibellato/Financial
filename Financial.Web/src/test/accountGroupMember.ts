import type { AccountGroupMemberDto } from '../api/types'

export function accountGroupMember(fields: Pick<AccountGroupMemberDto, 'accountId' | 'name' | 'templateName'> & Partial<AccountGroupMemberDto>): AccountGroupMemberDto {
  return {
    currency: 'GBP',
    isActive: true,
    balance: 0,
    currencyBalances: [{ currency: fields.currency ?? 'GBP', balance: fields.balance ?? 0 }],
    otherParticipant: null,
    roundUpTotal: null,
    cashbackTotal: null,
    statement: null,
    balanceIsOwed: false,
    totalOwed: null,
    nextStatement: null,
    potLinkedOwed: null,
    annualRatePercent: null,
    ...fields,
  }
}
