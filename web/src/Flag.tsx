import { useState } from 'react'

/** A country flag picture (flagcdn.com – Windows has no flag emoji); the country code when it can't be loaded. */
export function Flag({ code, big = false }: { code: string; big?: boolean }) {
  const [failed, setFailed] = useState(false)
  const cc = code.toLowerCase()
  if (!code || failed) return <span className={`cc ${big ? 'big' : ''}`}>{code}</span>
  const w = big ? 40 : 20
  return <img className={`flag-img ${big ? 'big' : ''}`} src={`https://flagcdn.com/w${w}/${cc}.png`} srcSet={`https://flagcdn.com/w${w * 2}/${cc}.png 2x`}
    width={w} alt={code} loading="lazy" onError={() => setFailed(true)} />
}
