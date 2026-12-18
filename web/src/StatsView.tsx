import { useEffect, useState } from 'react'
import { t } from './i18n'

type Pair = { key: string; value: number }
type Stats = { days: { day: string; views: number; visitors: number }[]; views: number; visitors: number; by: Record<string, Pair[]> }

const TAB: Record<string, string> = {
  routes: t('Explore', 'Odkrywaj'), match: t('Fly to a match', 'Doleć na mecz'), day: t('One day', 'Jeden dzień'), trip: t('Trip', 'Wyjazd'),
  route: t('Route prices', 'Ceny trasy'), watch: t('Watched', 'Obserwowane'), tickets: t('Match tickets', 'Bilety na mecze'), other: t('other', 'inne'),
}
const GROUPS: [string, string][] = [['tab', t('Tabs looked at', 'Oglądane zakładki')], ['ref', t('Came from', 'Skąd przyszli')], ['device', t('Device', 'Urządzenie')], ['lang', t('Language', 'Język')]]
const label = (group: string, key: string) => group === 'tab' ? TAB[key] ?? key
  : group === 'ref' ? (key === 'direct' ? t('typed / bookmark / app', 'wpisany adres / zakładka / aplikacja') : key)
  : group === 'device' ? ({ phone: t('phone', 'telefon'), desktop: t('computer', 'komputer') } as Record<string, string>)[key] ?? key : key

/** #/stats – the visit counts, for the owner (the key is in the server settings). Opening it stops counting this browser. */
export function StatsView() {
  const [key, setKey] = useState(() => localStorage.getItem('stats-key') ?? '')
  const [typed, setTyped] = useState(key)
  const [days, setDays] = useState(30)
  const [data, setData] = useState<Stats | null>(null)
  const [error, setError] = useState('')

  useEffect(() => {
    if (!key) return
    let stop = false
    fetch(`/api/stats?days=${days}`, { headers: { 'X-Stats-Key': key, 'X-Lang': t('en', 'pl') } })
      .then(async r => {
        if (stop) return
        if (r.status === 404) { setError(t('The stats are not switched on on this server.', 'Statystyki nie są włączone na tym serwerze.')); return }
        if (!r.ok) { setError(t('Wrong key.', 'Zły klucz.')); setData(null); return }
        setError(''); setData(await r.json())
        localStorage.setItem('stats-key', key); localStorage.setItem('no-count', '1')
      }).catch(() => { if (!stop) setError(t('No connection.', 'Brak połączenia.')) })
    return () => { stop = true }
  }, [key, days])

  const max = Math.max(1, ...(data?.days.map(d => d.views) ?? [1]))
  return (
    <main className="content stats">
      <h1>{t('Visits', 'Wejścia na stronę')}</h1>
      <form className="card stats-key" onSubmit={e => { e.preventDefault(); setKey(typed.trim()) }}>
        <label className="field"><span>{t('Key', 'Klucz')}</span><input type="password" value={typed} onChange={e => setTyped(e.target.value)} autoComplete="current-password" /></label>
        <button className="btn primary" type="submit">{t('Show', 'Pokaż')}</button>
        <label className="field"><span>{t('Period', 'Okres')}</span>
          <select value={days} onChange={e => setDays(Number(e.target.value))} aria-label={t('Period', 'Okres')}>
            {[7, 30, 90, 365].map(n => <option key={n} value={n}>{t(`last ${n} days`, `ostatnie ${n} dni`)}</option>)}
          </select>
        </label>
      </form>
      {error && <p className="error">{error}</p>}
      {data && (
        <>
          <p className="stats-total"><b>{data.visitors}</b> {t('people', 'osób')} · <b>{data.views}</b> {t('page openings', 'otwarć strony')}</p>
          <p className="small muted">{t('“People” – browsers on their first visit of a day (one person on two days counts twice). Your own browser is not counted after opening this page.',
            '„Osoby” – przeglądarki przy pierwszym wejściu danego dnia (ta sama osoba w dwa dni liczy się dwa razy). Twoja przeglądarka po otwarciu tej strony nie jest już liczona.')}</p>
          <table className="stats-days">
            <thead><tr><th>{t('Day', 'Dzień')}</th><th>{t('People', 'Osoby')}</th><th>{t('Openings', 'Otwarcia')}</th><th aria-hidden="true" /></tr></thead>
            <tbody>
              {data.days.map(d => (
                <tr key={d.day}><td>{d.day}</td><td>{d.visitors}</td><td>{d.views}</td>
                  <td aria-hidden="true"><i className="stats-bar" style={{ width: `${(d.views / max) * 100}%` }} /></td></tr>
              ))}
            </tbody>
          </table>
          <div className="stats-groups">
            {GROUPS.map(([g, title]) => (
              <section key={g} className="card"><h2>{title}</h2>
                {(data.by[g] ?? []).length === 0 ? <p className="muted small">–</p> : (
                  <ul>{data.by[g].map(p => <li key={p.key}><span>{label(g, p.key)}</span><b>{p.value}</b></li>)}</ul>
                )}
              </section>
            ))}
          </div>
        </>
      )}
    </main>
  )
}
