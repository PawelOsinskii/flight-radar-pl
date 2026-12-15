import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// Build trafia do API (src/Api/wwwroot) – aplikacja działa z jednego adresu: http://localhost:5070
export default defineConfig({
  plugins: [react()],
  server: { proxy: { '/api': 'http://localhost:5070' } },
  build: { outDir: '../src/Api/wwwroot', emptyOutDir: true },
})
