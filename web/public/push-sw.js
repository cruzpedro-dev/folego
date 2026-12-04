// Notificações do Fôlego. Este arquivo é importado pelo service worker gerado pelo vite-plugin-pwa
// (workbox.importScripts no vite.config.ts). A mensagem chega cifrada e o navegador já entrega o texto aberto.

self.addEventListener('push', (evento) => {
  let dados = {}
  try {
    dados = evento.data ? evento.data.json() : {}
  } catch {
    dados = { corpo: evento.data ? evento.data.text() : '' }
  }

  const titulo = dados.titulo || 'Fôlego'
  evento.waitUntil(
    self.registration.showNotification(titulo, {
      body: dados.corpo || '',
      icon: 'pwa-192x192.png',
      badge: 'pwa-64x64.png',
      // A mesma tag substitui a notificação anterior do mesmo tipo em vez de empilhar.
      tag: dados.tag || 'folego',
      renotify: true,
      lang: 'pt-BR',
      data: { url: dados.url || '/' },
    }),
  )
})

// Tocar na notificação abre o app na tela certa (rotas por hash: #/treino, #/checkin…).
self.addEventListener('notificationclick', (evento) => {
  evento.notification.close()
  const rota = (evento.notification.data && evento.notification.data.url) || '/'
  const destino = new URL(rota === '/' ? './' : `./#${rota}`, self.registration.scope).href

  evento.waitUntil(
    (async () => {
      const janelas = await self.clients.matchAll({ type: 'window', includeUncontrolled: true })
      for (const janela of janelas) {
        if (janela.url.startsWith(self.registration.scope) && 'focus' in janela) {
          await janela.focus()
          if ('navigate' in janela) await janela.navigate(destino)
          return
        }
      }
      await self.clients.openWindow(destino)
    })(),
  )
})

// O navegador pode trocar a inscrição sozinho (chave expirada). Sem o token de login aqui, o app refaz a
// inscrição na próxima vez que for aberto (api.ts: sincronizarNotificacoes).
