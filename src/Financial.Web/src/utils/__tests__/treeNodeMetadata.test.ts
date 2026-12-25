import { describe, expect, it } from 'vitest'
import { getMetaBoolean, getMetaString } from '../treeNodeMetadata'

describe('getMetaString', () => {
  it.each([
    [{ Name: 'VUSA' }, 'VUSA'],
    [{ Name: 7 }, ''],
    [{}, ''],
  ])('reads %o as %j', (metadata, expected) => {
    expect(getMetaString(metadata, 'Name')).toBe(expected)
  })
})

describe('getMetaBoolean', () => {
  it.each([
    [{ Flag: true }, true],
    [{ Flag: false }, false],
    [{ Flag: 'true' }, false],
    [{}, false],
  ])('reads %o as %j', (metadata, expected) => {
    expect(getMetaBoolean(metadata, 'Flag')).toBe(expected)
  })
})
