import { lazy, Suspense, type ComponentProps } from 'react'
import { t } from './i18n'

// the map (Leaflet, ~150 kB) is loaded only when a map is shown – the list views open without it
const Map = lazy(() => import('./MapView').then(m => ({ default: m.MapView })))

export function MapView(props: ComponentProps<typeof Map>) {
  return (
    <Suspense fallback={<p className="loading">{t('Loading the map…', 'Wczytuję mapę…')}</p>}>
      <Map {...props} />
    </Suspense>
  )
}
