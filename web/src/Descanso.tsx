import { useEffect, useRef, useState } from 'react'
import { formatarDuracao } from './formato'

type Props = { fimEm: number; total: number; aoMudarFim: (fimEm: number) => void; aoFechar: () => void }

/**
 * Cronômetro de descanso na parte de baixo da tela. Conta pela hora de término (e não de 1 em 1 s),
 * então continua certo mesmo se o celular travar a aba em segundo plano. No fim, vibra e apita.
 */
export function Descanso({ fimEm, total, aoMudarFim, aoFechar }: Props) {
  const [agora, setAgora] = useState(() => Date.now())
  const avisou = useRef(false)
  const restante = Math.max(0, (fimEm - agora) / 1000)
  const acabou = restante <= 0

  useEffect(() => {
    avisou.current = false
  }, [fimEm])

  useEffect(() => {
    const relogio = window.setInterval(() => setAgora(Date.now()), 250)
    return () => window.clearInterval(relogio)
  }, [])

  useEffect(() => {
    if (acabou && !avisou.current) {
      avisou.current = true
      avisar()
    }
  }, [acabou])

  return (
    <div className={`descanso${acabou ? ' descanso--fim' : ''}`} role="timer" aria-live="polite">
      <div className="descanso__barra" style={{ transform: `scaleX(${total > 0 ? restante / total : 0})` }} />
      <div className="descanso__conteudo">
        <span className="descanso__rotulo">{acabou ? 'Bora, próxima série!' : 'Descanso'}</span>
        {!acabou && <span className="descanso__tempo">{formatarDuracao(restante)}</span>}
        <div className="descanso__acoes">
          {!acabou && (
            <button type="button" onClick={() => aoMudarFim(fimEm + 15_000)}>
              +15 s
            </button>
          )}
          <button type="button" onClick={aoFechar}>
            {acabou ? 'Fechar' : 'Pular'}
          </button>
        </div>
      </div>
    </div>
  )
}

function avisar() {
  try {
    navigator.vibrate?.([200, 100, 200])
  } catch {
    // navegador sem vibração
  }
  try {
    const audio = new AudioContext()
    for (const [inicio, freq] of [
      [0, 880],
      [0.25, 1175],
    ] as const) {
      const osc = audio.createOscillator()
      const volume = audio.createGain()
      osc.frequency.value = freq
      volume.gain.setValueAtTime(0.2, audio.currentTime + inicio)
      volume.gain.exponentialRampToValueAtTime(0.001, audio.currentTime + inicio + 0.2)
      osc.connect(volume).connect(audio.destination)
      osc.start(audio.currentTime + inicio)
      osc.stop(audio.currentTime + inicio + 0.2)
    }
    window.setTimeout(() => void audio.close(), 1000)
  } catch {
    // navegador sem áudio
  }
}
