import type { BrokerDto } from '../api/types'

export function broker(fields: Pick<BrokerDto, 'name'> & Partial<BrokerDto>): BrokerDto {
  return {
    currency: 'BRL',
    status: 'Active',
    portfolioCount: 0,
    costBasisMethod: 'AverageCost',
    legalName: null,
    cnpj: null,
    includeInTithe: false,
    ...fields,
  }
}
