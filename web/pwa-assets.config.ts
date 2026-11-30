import { defineConfig, minimal2023Preset } from '@vite-pwa/assets-generator/config'

// Gera os ícones do app (favicon, ícone do celular, ícone "maskable") a partir do logo.
// Rodar com: npm run icones
export default defineConfig({
  preset: minimal2023Preset,
  images: ['public/logo.svg'],
})
