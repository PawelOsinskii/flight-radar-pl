import { useEffect, useState } from 'react'

/**
 * Loads data and re-asks every 2.5 s (the first few times sooner: the first prices come within seconds) while the server still has work queued (pending > 0) – prices arrive in the background.
 * A new key starts again; no key (nothing to look for yet) clears what was there.
 */
export function usePolling<T extends { pending: number }>(key: string | null, load: () => Promise<T>) {
  const [data, setData] = useState<T | null>(null)
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)

  useEffect(() => {
    if (!key) { setData(null); setError(''); setLoading(false); return }
    let stop = false
    let timer: ReturnType<typeof setTimeout>
    let asked = 0
    setData(null); setError(''); setLoading(true)
    const tick = () => load()
      .then(d => {
        if (stop) return
        setData(d); setLoading(false)
        if (d.pending > 0) timer = setTimeout(tick, ++asked < 6 ? 1200 : 2500)
      })
      .catch(e => { if (!stop) { setError(e.message); setLoading(false) } })
    tick()
    return () => { stop = true; clearTimeout(timer) }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key])

  return { data, error, loading }
}
