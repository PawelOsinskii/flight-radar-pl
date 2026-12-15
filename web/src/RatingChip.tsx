import { pln, verdictLabel } from './format'
import type { Rating } from './types'

/** A price rated against the route's history: "cheaper than 80% of prices, typically PLN 210". */
export function RatingChip({ price, rating }: { price: number | null; rating: Rating }) {
  const hint = rating.verdict === 'Unknown'
    ? `Not enough prices in this route's history yet (${rating.count}) – the rating appears after more searches.`
    : `Cheaper than ${rating.cheaperThan}% of ${rating.count} prices on this route (±30 days). Typically ${pln(rating.median)}, usually ${pln(rating.p25)}–${pln(rating.p75)}.`
  return (
    <span className={`price ${rating.verdict.toLowerCase()}`} title={hint}>
      <b>{pln(price)}</b>
      <small>{verdictLabel[rating.verdict]}{rating.median != null && rating.verdict !== 'Unknown' ? ` · typically ${pln(rating.median)}` : ''}</small>
    </span>
  )
}
