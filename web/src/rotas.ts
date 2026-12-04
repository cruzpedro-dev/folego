import { useEffect, useState } from 'react'

// Rotas por hash (#/treino): funcionam no GitHub Pages sem configurar o servidor.

function lerRota() {
  return window.location.hash.replace(/^#/, '') || '/'
}

export function useRota() {
  const [rota, setRota] = useState(lerRota)

  useEffect(() => {
    const aoMudar = () => {
      setRota(lerRota())
      window.scrollTo(0, 0)
    }
    window.addEventListener('hashchange', aoMudar)
    return () => window.removeEventListener('hashchange', aoMudar)
  }, [])

  return rota
}

export function navegar(rota: string) {
  window.location.hash = rota
}
