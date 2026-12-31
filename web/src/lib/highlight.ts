export type Part = { text: string; mark?: 'good' | 'bad' }

/**
 * Cuts a text into parts so that the words behind the verdict can be marked in it.
 * Longer words go first, as the API does: "적자 축소" must not be marked as "적자".
 */
export function highlight(text: string, good: string[], bad: string[]): Part[] {
  const marks = [
    ...good.map((word) => ({ word, mark: 'good' as const })),
    ...bad.map((word) => ({ word, mark: 'bad' as const })),
  ].sort((a, b) => b.word.length - a.word.length)

  let parts: Part[] = [{ text }]
  for (const { word, mark } of marks) {
    parts = parts.flatMap((part) =>
      part.mark
        ? [part]
        : part.text
            .split(word)
            .flatMap((piece, i): Part[] => (i === 0 ? [{ text: piece }] : [{ text: word, mark }, { text: piece }])),
    )
  }
  return parts.filter((part) => part.text !== '')
}
