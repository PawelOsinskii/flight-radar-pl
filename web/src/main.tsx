import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import App from './App'
import { StatsView } from './StatsView'
import './styles.css'

// #/stats – the owner's visit counts instead of the app
const stats = location.hash.startsWith('#/stats')
// typed into the address bar of an open page: only the part after # changes, so the page is loaded again
addEventListener('hashchange', () => { if (location.hash.startsWith('#/stats') !== stats) location.reload() })
createRoot(document.getElementById('root')!).render(<StrictMode>{stats ? <StatsView /> : <App />}</StrictMode>)
