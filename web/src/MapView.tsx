import L from 'leaflet'
import 'leaflet/dist/leaflet.css'
import { useEffect, useRef } from 'react'
import type { Airport } from './types'
import { t } from './i18n'

export type MapPoint = { airport: Airport; color: string; label?: string; title: string; onClick?: () => void }

const valid = (a: Airport) => !(a.lat === 0 && a.lon === 0)

function km(a: Airport, [lat, lon]: [number, number]) {
  const r = Math.PI / 180
  const h = Math.sin((lat - a.lat) * r / 2) ** 2 + Math.cos(a.lat * r) * Math.cos(lat * r) * Math.sin((lon - a.lon) * r / 2) ** 2
  return 12742 * Math.asin(Math.sqrt(h))
}

/** Gently curved arc between airports, so lines to nearby cities don't merge into one. */
function arc(a: Airport, b: Airport): L.LatLngExpression[] {
  const [x1, y1, x2, y2] = [a.lon, a.lat, b.lon, b.lat]
  const [mx, my] = [(x1 + x2) / 2, (y1 + y2) / 2]
  const [dx, dy] = [x2 - x1, y2 - y1]
  const [cx, cy] = [mx - dy * 0.15, my + dx * 0.15]
  const pts: L.LatLngExpression[] = []
  for (let i = 0; i <= 24; i++) {
    const t = i / 24
    const x = (1 - t) ** 2 * x1 + 2 * (1 - t) * t * cx + t ** 2 * x2
    const y = (1 - t) ** 2 * y1 + 2 * (1 - t) * t * cy + t ** 2 * y2
    pts.push([y, x])
  }
  return pts
}

/** OpenStreetMap map: origin airport, destinations with arcs in airline colours, optionally a price on the pin. */
export function MapView({ origins, points, height = 460 }: { origins: Airport[]; points: MapPoint[]; height?: number }) {
  const el = useRef<HTMLDivElement>(null)
  const map = useRef<L.Map | null>(null)
  const layer = useRef<L.LayerGroup | null>(null)
  const fitView = useRef<(() => void) | null>(null)

  useEffect(() => {
    const m = L.map(el.current!, { zoomControl: false, worldCopyJump: true, attributionControl: true, minZoom: 2,
      maxBounds: [[-75, -400], [85, 400]], maxBoundsViscosity: 1 }).setView([50, 15], 4)
    L.control.zoom({ zoomInTitle: t('Zoom in', 'Przybliż'), zoomOutTitle: t('Zoom out', 'Oddal') }).addTo(m)
    L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 12, attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
    }).addTo(m)
    layer.current = L.layerGroup().addTo(m)
    map.current = m
    // a view kept in the page while another tab is shown has no size – redraw when it is shown again
    // and zoom to the pins again if they were placed while it had no size (fitting a 0×0 map zooms out to the whole world)
    let wasEmpty = el.current!.clientWidth === 0
    const seen = new ResizeObserver(() => {
      const empty = el.current!.clientWidth === 0
      if (empty) { wasEmpty = true; return }
      m.invalidateSize()
      if (wasEmpty) { wasEmpty = false; fitView.current?.() }
    })
    seen.observe(el.current!)
    return () => { seen.disconnect(); m.remove(); map.current = null }
  }, [])

  useEffect(() => {
    const m = map.current
    const g = layer.current
    if (!m || !g) return
    g.clearLayers()
    const start = origins.filter(valid)
    const bounds: L.LatLngExpression[] = start.map(a => [a.lat, a.lon])
    for (const p of points.filter(p => valid(p.airport))) {
      const from = start[0]
      if (from) L.polyline(arc(from, p.airport), { color: p.color, weight: 1.5, opacity: 0.55, interactive: false }).addTo(g)
      const at: L.LatLngExpression = [p.airport.lat, p.airport.lon]
      const marker = p.label
        ? L.marker(at, { icon: L.divIcon({ className: 'pin', html: `<span style="--c:${p.color}">${p.label}</span>`, iconSize: undefined }) })
        : L.circleMarker(at, { radius: 5, color: '#fff', weight: 1.5, fillColor: p.color, fillOpacity: 1 })
      marker.bindTooltip(p.title)
      if (p.onClick) marker.on('click', p.onClick)
      marker.addTo(g)
      bounds.push(at)
    }
    for (const a of start)
      L.circleMarker([a.lat, a.lon], { radius: 8, color: '#fff', weight: 2, fillColor: '#111827', fillOpacity: 1 })
        .bindTooltip(`${a.city} – ${a.name} (${a.iata})`).addTo(g)
    // far destinations (Bangkok, New York) would zoom the map out to the whole world – fit to the nearer ones when there are enough
    // and a few outliers (Lapland, Egypt) would leave Europe tiny – fit to the nearest 80% of the rest
    const near = start[0]
      ? bounds.map(b => ({ b, d: km(start[0], b as [number, number]) })).filter(x => x.d < 3200).sort((x, y) => x.d - y.d).map(x => x.b)
      : bounds
    const fit = near.length >= 4 ? near.slice(0, Math.max(4, Math.ceil(near.length * 0.8))) : bounds
    fitView.current = () => {
      m.invalidateSize()   // the map may have been created before its box got its final size
      if (fit.length > 1) m.fitBounds(L.latLngBounds(fit), { padding: [30, 30], maxZoom: 7 })
      else if (bounds.length === 1) m.setView(bounds[0], 6)
    }
    if (el.current!.clientWidth > 0) fitView.current()
  }, [origins, points])

  return <div ref={el} className="map" style={{ height }} role="region" aria-label={t('Route map', 'Mapa tras')} />
}
