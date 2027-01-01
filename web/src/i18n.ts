/**
 * English or Polish. The choice is kept in this browser; the first visit follows the browser's language.
 * t('Explore', 'Odkrywaj') – the text in the current language. Switching reloads the page (rare, and everything is in one language then).
 */
export type Lang = 'en' | 'pl'

const pick = (): Lang => {
  try {
    // ?lang=pl / ?lang=en (e.g. from the Polish address) chooses and is remembered
    const asked = typeof location !== 'undefined' ? new URLSearchParams(location.search).get('lang') : null
    if (asked === 'en' || asked === 'pl') {
      // out of the address at once: otherwise the EN / PL switch, which reloads the page, would be overruled by it
      const u = new URL(location.href)
      u.searchParams.delete('lang')
      history.replaceState(null, '', u.pathname + u.search + u.hash)
      localStorage.setItem('lang', asked)
      return asked
    }
    // the Polish home page has its own address, so search engines find both languages
    if (typeof location !== 'undefined' && /^\/pl(\/|$)/.test(location.pathname)) { localStorage.setItem('lang', 'pl'); return 'pl' }
    const saved = localStorage.getItem('lang')
    if (saved === 'en' || saved === 'pl') return saved
  } catch { /* private mode */ }
  return typeof navigator !== 'undefined' && navigator.language?.toLowerCase().startsWith('pl') ? 'pl' : 'en'
}

export const lang: Lang = pick()
export const pl = lang === 'pl'
export const t = (en: string, polish: string) => (pl ? polish : en)
export const locale = pl ? 'pl-PL' : 'en-GB'

/** The tab is remembered for the reload: a tab without a search has nothing in the address to open it again. */
export function setLang(l: Lang, tab: string) {
  try { localStorage.setItem('lang', l); sessionStorage.setItem('keep-tab', tab) } catch { /* ignore */ }
  const home = l === 'pl' ? '/pl/' : '/'
  if (location.pathname === home) location.reload()
  else location.href = home + location.hash
}

/** Polish plural: 1 noc, 2–4 noce, 5+ nocy (12–14 nocy). */
export const plural = (n: number, one: string, few: string, many: string) => {
  if (n === 1) return one
  const d = n % 10, h = n % 100
  return d >= 2 && d <= 4 && (h < 12 || h > 14) ? few : many
}
/** "3 flights" / "3 loty" */
export const count = (n: number, en1: string, enN: string, pl1: string, pl2: string, pl5: string) =>
  `${n} ${pl ? plural(n, pl1, pl2, pl5) : n === 1 ? en1 : enN}`
