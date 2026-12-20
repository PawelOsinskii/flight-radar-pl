import { lang } from './i18n'

/**
 * The visit counter: the page tells the server it was opened (and which tab is looked at). Only numbers are kept –
 * no cookies, no addresses; whether this browser was already here today is remembered in its own storage.
 * The owner's browser is not counted once it has opened the stats page.
 */
const send = (body: object) => {
  if (localStorage.getItem('no-count') === '1') return
  fetch('/api/visit', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body), keepalive: true }).catch(() => {})
}

export function countPage(tab: string) {
  const day = new Date().toISOString().slice(0, 10)
  const firstToday = localStorage.getItem('visit-day') !== day
  localStorage.setItem('visit-day', day)
  let ref: string | null = null
  try { if (document.referrer && new URL(document.referrer).host !== location.host) ref = document.referrer } catch { /* no referrer */ }
  send({ tab, page: true, firstToday, device: matchMedia('(max-width: 700px)').matches ? 'phone' : 'desktop', lang, ref })
}

export const countTab = (tab: string) => send({ tab })
