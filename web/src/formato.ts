// Números e datas no jeito brasileiro.

export const formatarNumero = (n: number, casas = 1) =>
  n.toLocaleString('pt-BR', { maximumFractionDigits: casas })

/** "seg., 30/11" */
export const formatarDia = (iso: string) =>
  new Date(iso).toLocaleDateString('pt-BR', { weekday: 'short', day: '2-digit', month: '2-digit' })

/** "1:05" ou "12:30" (min:seg) ou "1:02:03". */
export function formatarDuracao(segundos: number) {
  const s = Math.max(0, Math.round(segundos))
  const h = Math.floor(s / 3600)
  const m = Math.floor((s % 3600) / 60)
  const ss = String(s % 60).padStart(2, '0')
  return h > 0 ? `${h}:${String(m).padStart(2, '0')}:${ss}` : `${m}:${ss}`
}

/** "3 × 8–12" ou "3 × 30–45 s" */
export function formatarPrescricao(series: number, min: number, max: number, medida: 'Repeticoes' | 'Segundos') {
  const faixa = min === max ? `${min}` : `${min}–${max}`
  return `${series} × ${faixa}${medida === 'Segundos' ? ' s' : ''}`
}

/** "1 série", "3 séries". */
export const plural = (n: number, singular: string, pluralForma: string) => `${n} ${n === 1 ? singular : pluralForma}`

/** "no almoço", "na ceia" (para frases como "Registrar no almoço"). */
export const naRefeicao = (nome: string) => `${nome === 'Ceia' ? 'na' : 'no'} ${nome.toLowerCase()}`

/** "ao almoço", "à ceia". */
export const aRefeicao = (nome: string) => `${nome === 'Ceia' ? 'à' : 'ao'} ${nome.toLowerCase()}`

/** Aceita "42,5" e "42.5". */
export const lerNumero = (texto: string) => Number(texto.trim().replace(',', '.'))
