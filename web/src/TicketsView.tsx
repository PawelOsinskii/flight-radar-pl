import { useEffect, useState } from 'react'
import { api } from './api'
import { longDay, pln } from './format'
import { Flag } from './Flag'
import { Pass } from './Pass'
import { parseSide } from './Places'
import type { MatchShare } from './share'
import type { TicketOffer, TicketsResult } from './types'
import { pl, plural, t } from './i18n'
import { External, Pin } from './icons'

const hm = (iso: string) => iso.slice(11, 16)
const title = (o: TicketOffer) => `${o.fixture.home} – ${o.fixture.away}`
const when = (o: TicketOffer) => `${longDay(o.fixture.kickoffLocal)}${o.fixture.kickoffKnown ? `, ${hm(o.fixture.kickoffLocal)}` : ''}`

/** "Fly to this match": the match tab with this fixture's stadium and day, the rest as last set there. */
function matchOf(o: TicketOffer): MatchShare | null {
  const home = o.fixture.homeTeam
  if (!home) return null
  const get = (k: string, d: string) => localStorage.getItem(k) ?? d
  return {
    mode: 'team', team: home.id, teamCc: home.country,
    venue: { lat: home.lat, lon: home.lon, country: home.country, name: home.venue ?? o.fixture.venue },
    date: o.fixture.kickoffLocal.slice(0, 10), kick: o.fixture.kickoffKnown ? hm(o.fixture.kickoffLocal) : '20:00',
    out: parseSide(get('match-from', ''), { kind: 'country', cc: 'PL' }), back: parseSide(get('match-back', ''), { kind: 'same' }),
    oneWay: get('match-trip', 'return') === 'oneway', travellers: Number(get('match-travellers', '1')) || 1,
    radius: Number(get('match-radius', '250')) || 250, before: Number(get('match-before', '2')), after: Number(get('match-after', '1')), changes: false,
  }
}

/** Match tickets offered by the organiser – write on WhatsApp to get them; each offer can also open "Fly to a match". */
export function TicketsView({ onFly }: { onFly: (m: MatchShare) => void }) {
  const [data, setData] = useState<TicketsResult | null>(null)
  const [error, setError] = useState('')
  useEffect(() => { api.tickets().then(setData).catch(e => setError(e.message)) }, [])

  const write = (o: TicketOffer) => {
    const text = t(`Hi! I'm interested in tickets for ${title(o)} (${when(o)}).`, `Cześć! Interesują mnie bilety na mecz ${title(o)} (${when(o)}).`)
    return `https://wa.me/${data!.whatsApp}?text=${encodeURIComponent(text)}`
  }

  return (
    <>
      <section className="card tickets-intro">
        <h2>{t('Match tickets', 'Bilety na mecze')}</h2>
        <p className="muted">{t('Tickets I can get for you. Write on WhatsApp – I will reply with the seats and the price. Then fly there with “Fly to this match”.',
          'Bilety, które mogę dla Ciebie załatwić. Napisz na WhatsAppie – odpiszę z miejscami i ceną. Potem sprawdź loty przyciskiem „Doleć na ten mecz”.')}</p>
      </section>
      {error && <p className="error">{error}</p>}
      {!data && !error && <p className="loading">{t('Loading the offers…', 'Wczytuję oferty…')}</p>}
      {data && data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}
      {data && data.offers.length === 0 && <p className="muted">{t('No offers right now – check again soon.', 'Na razie brak ofert – zajrzyj niedługo.')}</p>}
      {data && data.offers.length > 0 && (
        <ul className="cards" aria-label={t('Ticket offers', 'Oferty biletów')}>
          {data.offers.map(o => {
            const m = matchOf(o)
            return (
              <Pass key={o.fixture.kickoffUtc + o.fixture.home} tone="trip" label={title(o)}
                main={<>
                  <div className="pass-head"><span>{o.fixture.competition}</span>{o.sample && <span className="sample">{t('Sample offer', 'Przykładowa oferta')}</span>}</div>
                  <h3 className="ticket-match">{o.fixture.homeTeam && <Flag code={o.fixture.homeTeam.country} />} {title(o)}</h3>
                  <p className="ticket-when"><b>{when(o)}</b>{!o.fixture.kickoffKnown && <span className="muted"> · {t('time not set yet', 'godzina jeszcze nieustalona')}</span>}</p>
                  <p className="small"><Pin size={14} /> {o.fixture.homeTeam?.venue ?? o.fixture.venue}{o.fixture.homeTeam?.city ? `, ${o.fixture.homeTeam.city}` : ''}</p>
                  {o.seats && <p className="small">{t('Seats', 'Miejsca')}: <b>{o.seats}</b></p>}
                  {o.note && <p className="small muted">{o.note}</p>}
                </>}
                stub={<>
                  <small className="stub-k">{t('Price', 'Cena')}</small>
                  <b className="price-big">{o.pricePln != null ? pln(o.pricePln) : t('on request', 'do ustalenia')}</b>
                  {o.count != null && <small className="muted">{o.count} {pl ? plural(o.count, 'bilet', 'bilety', 'biletów') : `ticket${o.count > 1 ? 's' : ''}`}</small>}
                  {data.whatsApp
                    ? <a className="btn primary whatsapp" href={write(o)} target="_blank" rel="noreferrer">{t('Get in touch on WhatsApp', 'Odezwij się na WhatsAppie')} <External size={14} /></a>
                    : <small className="muted">{t('Contact coming soon.', 'Kontakt wkrótce.')}</small>}
                  {m && <button type="button" className="btn" onClick={() => onFly(m)}>✈️ {t('Fly to this match', 'Doleć na ten mecz')}</button>}
                </>} />
            )
          })}
        </ul>
      )}
    </>
  )
}
