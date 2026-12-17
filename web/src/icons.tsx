import type { ReactNode } from 'react'

/** Small line icons drawn for this app (24×24, stroke = current text colour). */
function Svg({ children, size = 20, title }: { children: ReactNode; size?: number; title?: string }) {
  return (
    <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={1.8}
      strokeLinecap="round" strokeLinejoin="round" aria-hidden={title ? undefined : true} role={title ? 'img' : undefined}>
      {title && <title>{title}</title>}
      {children}
    </svg>
  )
}

type P = { size?: number; title?: string }
export const Plane = (p: P) => <Svg {...p}><path d="M2.5 12.5 9 11l4-7h2l-2 7 5.5-.5L20.5 8H22l-1 4 1 4h-1.5L18.5 13.5 13 13l2 7h-2l-4-7-6.5-1.5z" /></Svg>
export const TakeOff = (p: P) => <Svg {...p}><path d="M3 20h18" /><path d="m4 14 4.5-1.2 3.7-5.6 1.6-.4-1.6 5 5-1.4 1.8-2.1 1.3-.3-.5 3.6-14 4z" /></Svg>
export const Landing = (p: P) => <Svg {...p}><path d="M3 20h18" /><path d="m4 9 2.5 4.5 13 3.5.6-1.3-3.4-2.5-4.4-1.3-1.8-5.6-1.5-.4.4 5.1-4.4-1.3L4 7.6z" /></Svg>
export const Globe = (p: P) => <Svg {...p}><circle cx="12" cy="12" r="9" /><ellipse cx="12" cy="12" rx="4" ry="9" /><path d="M3 12h18" /></Svg>
export const Calendar = (p: P) => <Svg {...p}><rect x="3" y="5" width="18" height="16" rx="2.5" /><path d="M3 10h18M8 3v4M16 3v4" /><path d="M8 14h2M14 14h2M8 17.5h2" /></Svg>
export const Suitcase = (p: P) => <Svg {...p}><rect x="3" y="7" width="18" height="13" rx="2.5" /><path d="M9 7V5a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1v2M3 13h18M8 7v13M16 7v13" /></Svg>
export const Chart = (p: P) => <Svg {...p}><path d="M3 3v18h18" /><path d="m7 15 4-5 3 3 5-6" /></Svg>
export const MapIcon = (p: P) => <Svg {...p}><path d="m3 6 6-2 6 2 6-2v14l-6 2-6-2-6 2z" /><path d="M9 4v14M15 6v14" /></Svg>
export const List = (p: P) => <Svg {...p}><path d="M9 6h12M9 12h12M9 18h12" /><circle cx="4.5" cy="6" r="1" /><circle cx="4.5" cy="12" r="1" /><circle cx="4.5" cy="18" r="1" /></Svg>
export const Swap = (p: P) => <Svg {...p}><path d="M7 4 3 8l4 4M3 8h14M17 20l4-4-4-4M21 16H7" /></Svg>
export const Search = (p: P) => <Svg {...p}><circle cx="11" cy="11" r="7" /><path d="m20 20-4-4" /></Svg>
export const Ball = (p: P) => <Svg {...p}><circle cx="12" cy="12" r="9" /><path d="m12 7 4 3-1.5 4.5h-5L8 10z" /><path d="M12 7V3.5M16 10l3.5-1.5M14.5 14.5l2 3M9.5 14.5l-2 3M8 10 4.5 8.5" /></Svg>
export const Pin = (p: P) => <Svg {...p}><path d="M12 21s7-6.2 7-12a7 7 0 1 0-14 0c0 5.8 7 12 7 12z" /><circle cx="12" cy="9" r="2.5" /></Svg>
export const Clock = (p: P) => <Svg {...p}><circle cx="12" cy="12" r="9" /><path d="M12 7v5l3 2" /></Svg>
export const External = (p: P) => <Svg {...p}><path d="M14 4h6v6M20 4l-9 9M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5" /></Svg>
export const Arrow = (p: P) => <Svg {...p}><path d="M4 12h16M14 6l6 6-6 6" /></Svg>
export const Back = (p: P) => <Svg {...p}><path d="M20 12H4M10 6l-6 6 6 6" /></Svg>
export const Tag = (p: P) => <Svg {...p}><path d="M3 12V4a1 1 0 0 1 1-1h8l9 9-9 9z" /><circle cx="7.5" cy="7.5" r="1.5" /></Svg>
export const Close = (p: P) => <Svg {...p}><path d="M6 6l12 12M18 6 6 18" /></Svg>
export const Filter = (p: P) => <Svg {...p}><path d="M3 5h18l-7 8v6l-4 2v-8z" /></Svg>
export const Bed = (p: P) => <Svg {...p}><path d="M3 18V6M3 14h18v4M21 14v-2a3 3 0 0 0-3-3h-7v5" /><circle cx="7" cy="11" r="2" /></Svg>
export const Share = (p: P) => <Svg {...p}><circle cx="18" cy="5" r="2.5" /><circle cx="6" cy="12" r="2.5" /><circle cx="18" cy="19" r="2.5" /><path d="m8.2 10.8 7.6-4.4M8.2 13.2l7.6 4.4" /></Svg>
export const Star = (p: P) => <Svg {...p}><path d="m12 3 2.7 5.6 6.1.8-4.5 4.2 1.1 6.1L12 16.8l-5.4 2.9 1.1-6.1-4.5-4.2 6.1-.8z" /></Svg>
export const Ticket = (p: P) => <Svg {...p}><path d="M3 8a2 2 0 0 0 2-2h14a2 2 0 0 0 2 2v2a2 2 0 0 0 0 4v2a2 2 0 0 0-2 2H5a2 2 0 0 0-2-2v-2a2 2 0 0 0 0-4z" /><path d="M14 6v12" strokeDasharray="2 2" /></Svg>
export const Hourglass = (p: P) => <Svg {...p}><path d="M6 3h12M6 21h12M7 3c0 5 10 5 10 9s-10 4-10 9M17 3c0 5-10 5-10 9" /></Svg>

/** A classic black-and-white football (fixed colours, also on the white selected tab). */
export const SoccerBall = ({ size = 24 }: { size?: number }) => (
  <svg width={size} height={size} viewBox="0 0 64 64" aria-hidden="true" className="soccer-ball">
    <defs>
      <radialGradient id="ball-shade" cx="0.38" cy="0.32" r="0.75">
        <stop offset="0" stopColor="#ffffff" /><stop offset="0.7" stopColor="#eef1f5" /><stop offset="1" stopColor="#b9c2cf" />
      </radialGradient>
      <clipPath id="ball-clip"><circle cx="32" cy="32" r="29" /></clipPath>
    </defs>
    <circle cx="32" cy="32" r="29" fill="url(#ball-shade)" />
    <g clipPath="url(#ball-clip)" fill="#1f2937">
      <polygon points="32,21 42.5,28.6 38.5,41 25.5,41 21.5,28.6" />
      <polygon points="32,1 41,6 38,13 26,13 23,6" />
      <polygon points="59,22 64,33 58,40 51,35 52,24" />
      <polygon points="46,58 38,64 31,61 35,53 44,51" />
      <polygon points="18,58 26,64 33,61 29,53 20,51" />
      <polygon points="5,22 0,33 6,40 13,35 12,24" />
    </g>
    <g stroke="#1f2937" strokeWidth="1.6" fill="none" clipPath="url(#ball-clip)">
      <path d="M32 21V13M42.5 28.6 52 24M38.5 41 44 51M25.5 41 20 51M21.5 28.6 12 24" />
    </g>
    <circle cx="32" cy="32" r="29" fill="none" stroke="#1f2937" strokeWidth="1.6" />
  </svg>
)
