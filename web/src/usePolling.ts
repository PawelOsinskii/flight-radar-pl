import { useEffect, useState } from 'react'

/**
 * Pobiera dane i dopytuje co 2,5 s, dopóki serwer ma coś w kolejce (pending > 0) – ceny Wizz Air dochodzą w tle.
 * Zmiana klucza zaczyna od nowa.
 */
export function usePolling<T extends { pending: number }>(key: string | null, load: () => Promise<T>) {
  const [data, setData] = useState<T | null>(null)
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)

  useEffect(() => {
    if (!key) return
    let stop = false
    let timer: ReturnType<typeof setTimeout>
    setData(null); setError(''); setLoading(true)
    const tick = () => load()
      .then(d => {
        if (stop) return
        setData(d); setLoading(false)
        if (d.pending > 0) timer = setTimeout(tick, 2500)
      })
      .catch(e => { if (!stop) { setError(e.message); setLoading(false) } })
    tick()
    return () => { stop = true; clearTimeout(timer) }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key])

  return { data, error, loading }
}
