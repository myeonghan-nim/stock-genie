/**
 * The page to go to after logging in, taken from the address bar and so never trusted:
 * anything that could lead to another site becomes the portfolio list.
 */
export function safeNext(next: string | null, fallback: string): string {
  if (!next?.startsWith('/')) return fallback
  const url = URL.parse(next, 'http://this.invalid')
  // "/.//other.example" stays on this host while it is parsed but turns into "//other.example".
  if (url?.origin !== 'http://this.invalid' || url.pathname.startsWith('//')) return fallback
  return url.pathname + url.search
}

/** The page a request belongs to, without the name of the form action that was called on it. */
export function pageOf(url: URL): string {
  const search = new URLSearchParams([...url.searchParams].filter(([name]) => !name.startsWith('/')))
  return url.pathname + (search.size > 0 ? `?${search}` : '')
}
