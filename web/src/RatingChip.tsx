import { pln, verdictLabel } from './format'
import type { Rating } from './types'

/** Cena z oceną na tle historii trasy: „taniej niż 80% cen, typowo 210 zł”. */
export function RatingChip({ price, rating }: { price: number | null; rating: Rating }) {
  const hint = rating.verdict === 'Unknown'
    ? `Za mało cen w historii tej trasy (${rating.count}) – ocena pojawi się po kolejnych wyszukiwaniach.`
    : `Taniej niż ${rating.cheaperThan}% z ${rating.count} cen na tej trasie (±30 dni). Typowo ${pln(rating.median)}, zwykle ${pln(rating.p25)}–${pln(rating.p75)}.`
  return (
    <span className={`price ${rating.verdict.toLowerCase()}`} title={hint}>
      <b>{pln(price)}</b>
      <small>{verdictLabel[rating.verdict]}{rating.median != null && rating.verdict !== 'Unknown' ? ` · typowo ${pln(rating.median)}` : ''}</small>
    </span>
  )
}
