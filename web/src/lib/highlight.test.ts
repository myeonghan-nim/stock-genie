import { expect, test } from 'vitest'
import { highlight } from './highlight.js'

test('marks every place a word appears', () => {
  expect(highlight('수주 늘고 수주 확대', ['수주'], [])).toEqual([
    { text: '수주', mark: 'good' },
    { text: ' 늘고 ' },
    { text: '수주', mark: 'good' },
    { text: ' 확대' },
  ])
})

test('a longer word wins over a shorter one inside it', () => {
  expect(highlight('적자 축소, 다른 곳은 적자', ['적자 축소'], ['적자'])).toEqual([
    { text: '적자 축소', mark: 'good' },
    { text: ', 다른 곳은 ' },
    { text: '적자', mark: 'bad' },
  ])
})

test('a text without marks stays whole', () => {
  expect(highlight('<b>그대로</b>', [], [])).toEqual([{ text: '<b>그대로</b>' }])
})
