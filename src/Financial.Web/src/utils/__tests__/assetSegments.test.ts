import { describe, expect, it } from 'vitest'
import { distinctSegments, groupBySegment } from '../assetSegments'

describe('distinctSegments', () => {
  it('lists each segment once, alphabetically, ignoring case and surrounding spaces', () => {
    expect(distinctSegments(['Paper', ' logistics ', null, 'Logistics', '  ', undefined, 'Banks'])).toEqual([
      'Banks',
      'logistics',
      'Paper',
    ])
  })

  it('returns no segments when none are set', () => {
    expect(distinctSegments([null, undefined, ''])).toEqual([])
  })
})

describe('groupBySegment', () => {
  it('gathers each segment, named after its first item alphabetically, with No segment last', () => {
    const groups = groupBySegment([
      { assetName: 'ZZZZ11', segment: 'paper' },
      { assetName: 'NONE11', segment: null },
      { assetName: 'AAAA11', segment: 'Paper' },
      { assetName: 'LOGI11', segment: 'Logistics' },
      { assetName: 'BLNK11', segment: null },
    ])

    expect(groups.map(({ name, items }) => [name, items.map((item) => item.assetName)])).toEqual([
      ['Logistics', ['LOGI11']],
      ['Paper', ['AAAA11', 'ZZZZ11']],
      ['No segment', ['BLNK11', 'NONE11']],
    ])
  })
})
