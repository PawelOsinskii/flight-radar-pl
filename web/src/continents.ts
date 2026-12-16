import { t } from './i18n'
/** Continents for filtering destinations (Turkey and Cyprus counted with Europe, as on most flight sites). */
export type Continent = 'EU' | 'AS' | 'AF' | 'NA' | 'SA' | 'OC'

const LISTS: Record<Continent, string> = {
  EU: 'AD AL AT BA BE BG BY CH CY CZ DE DK EE ES FI FO FR GB GG GI GR HR HU IE IM IS IT JE LI LT LU LV MC MD ME MK MT NL NO PL PT RO RS RU SE SI SJ SK SM TR UA VA XK',
  AS: 'AE AF AM AZ BD BH BN BT CN GE HK ID IL IN IQ IR JO JP KG KH KP KR KW KZ LA LB LK MM MN MO MV MY NP OM PH PK PS QA SA SG SY TH TJ TL TM TW UZ VN YE',
  AF: 'AO BF BI BJ BW CD CF CG CI CM CV DJ DZ EG EH ER ET GA GH GM GN GQ GW KE KM LR LS LY MA MG ML MR MU MW MZ NA NE NG RE RW SC SD SL SN SO SS ST SZ TD TG TN TZ UG YT ZA ZM ZW',
  NA: 'AG AI AW BB BL BM BQ BS BZ CA CR CU CW DM DO GD GL GP GT HN HT JM KN KY LC MF MQ MS MX NI PA PM PR SV SX TC TT US VC VG VI',
  SA: 'AR BO BR CL CO EC FK GF GY PE PY SR UY VE',
  OC: 'AS AU CK FJ FM GU KI MH MP NC NF NR NU NZ PF PG PN PW SB TO TV VU WF WS',
}

const BY_COUNTRY = new Map<string, Continent>(
  (Object.entries(LISTS) as [Continent, string][]).flatMap(([c, list]) => list.split(' ').map(code => [code, c] as const)))

export const continentOf = (country: string): Continent | undefined => BY_COUNTRY.get(country.toUpperCase())

export const CONTINENTS: { id: Continent; name: string; icon: string }[] = [
  { id: 'EU', name: t('Europe', 'Europa'), icon: '🌍' },
  { id: 'AS', name: t('Asia & Middle East', 'Azja i Bliski Wschód'), icon: '🌏' },
  { id: 'AF', name: t('Africa', 'Afryka'), icon: '🌍' },
  { id: 'NA', name: t('North America', 'Ameryka Północna'), icon: '🌎' },
  { id: 'SA', name: t('South America', 'Ameryka Południowa'), icon: '🌎' },
  { id: 'OC', name: t('Oceania', 'Oceania'), icon: '🌏' },
]
