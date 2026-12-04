import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'
import { VitePWA } from 'vite-plugin-pwa'

// https://vite.dev/config/
export default defineConfig({
  // No GitHub Pages o app fica em /folego/; no PC, na raiz. O deploy define VITE_BASE.
  base: process.env.VITE_BASE ?? '/',
  plugins: [
    react(),
    VitePWA({
      registerType: 'autoUpdate',
      includeAssets: ['favicon.ico', 'logo.svg', 'apple-touch-icon-180x180.png'],
      // Recebe as notificações (public/push-sw.js) dentro do service worker gerado.
      workbox: { importScripts: ['push-sw.js'] },
      manifest: {
        name: 'Fôlego',
        short_name: 'Fôlego',
        description: 'Nutrição, treino, hábitos e exames num lugar só.',
        lang: 'pt-BR',
        theme_color: '#0f766e',
        background_color: '#f0fdfa',
        display: 'standalone',
        icons: [
          { src: 'pwa-64x64.png', sizes: '64x64', type: 'image/png' },
          { src: 'pwa-192x192.png', sizes: '192x192', type: 'image/png' },
          { src: 'pwa-512x512.png', sizes: '512x512', type: 'image/png' },
          { src: 'maskable-icon-512x512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' },
        ],
      },
    }),
  ],
})
