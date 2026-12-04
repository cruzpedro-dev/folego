import { useEffect, useState, type FormEvent } from 'react'
import { apagarCheckin, buscarCheckins, registrarCheckin, type CheckinItem, type Checkins } from './api'
import { formatarDia, formatarNumero, lerNumero } from './formato'
import { navegar } from './rotas'

/** Check-in semanal: peso (e cintura), tendência e os ajustes automáticos da meta. */
export function TelaCheckin({ aoMudarPeso }: { aoMudarPeso: () => void }) {
  const [dados, setDados] = useState<Checkins | null>(null)
  const [erro, setErro] = useState<string | null>(null)

  useEffect(() => {
    buscarCheckins().then(setDados, (e: unknown) => setErro(e instanceof Error ? e.message : String(e)))
  }, [])

  if (!dados) {
    return (
      <main className="pagina">
        <h1>Check-in semanal</h1>
        {erro ? <p className="erro">{erro}</p> : <p className="lema">Carregando…</p>}
      </main>
    )
  }

  const { analise } = dados

  return (
    <main className="pagina">
      <header className="pagina__topo">
        <button type="button" className="link link--voltar" onClick={() => navegar('/')}>
          ← Início
        </button>
        <h1>Check-in semanal</h1>
        <p className="lema">
          Uma vez por semana, de preferência no mesmo dia e horário (de manhã, em jejum). O Fôlego olha a tendência do
          peso e ajusta a sua meta de calorias.
        </p>
      </header>

      <FormCheckin
        pendente={dados.checkinPendente}
        proximo={dados.proximoCheckin}
        pesoAnterior={dados.checkins[0]?.pesoKg}
        aoSalvar={async (d) => {
          setDados(await registrarCheckin(d))
          aoMudarPeso()
        }}
      />

      <section className="cartao">
        <h2>Tendência</h2>
        {analise.dadosSuficientes && analise.tendenciaKgPorSemana != null && (
          <p className="cartao__numero">
            {analise.tendenciaKgPorSemana > 0 ? '+' : analise.tendenciaKgPorSemana < 0 ? '−' : ''}
            {formatarNumero(Math.abs(analise.tendenciaKgPorSemana), 2)} <span className="cartao__unidade">kg por semana</span>
          </p>
        )}
        <p>{analise.mensagem}</p>
        {dados.ajusteAtualKcal !== 0 && (
          <p className="cartao__legenda">
            Ajuste atual da meta: {dados.ajusteAtualKcal > 0 ? '+' : '−'}
            {Math.abs(dados.ajusteAtualKcal)} kcal
            {dados.plano?.plano && ` · meta de hoje: ${formatarNumero(dados.plano.plano.metaKcal, 0)} kcal`}
          </p>
        )}
      </section>

      {dados.checkins.length >= 2 && <GraficoPeso checkins={dados.checkins} />}

      {dados.ajustes.length > 0 && (
        <section className="secao">
          <h2>Ajustes da meta</h2>
          <ul className="lista-ajustes">
            {dados.ajustes.map((a) => (
              <li key={`${a.data}-${a.ajusteTotalKcal}`} className="cartao">
                <strong>
                  {formatarDia(`${a.data}T12:00:00`)}: {a.deltaKcal > 0 ? '+' : '−'}
                  {Math.abs(a.deltaKcal)} kcal
                </strong>
                <p className="detalhe">{a.motivo}</p>
              </li>
            ))}
          </ul>
        </section>
      )}

      {dados.checkins.length > 0 && (
        <section className="secao">
          <h2>Histórico</h2>
          <ul className="lista-simples historico-peso">
            {dados.checkins.map((c) => (
              <LinhaCheckin
                key={c.id}
                checkin={c}
                aoApagar={async () => {
                  await apagarCheckin(c.id)
                  setDados(await buscarCheckins())
                }}
              />
            ))}
          </ul>
        </section>
      )}
    </main>
  )
}

function FormCheckin({
  pendente,
  proximo,
  pesoAnterior,
  aoSalvar,
}: {
  pendente: boolean
  proximo: string | null
  pesoAnterior: number | undefined
  aoSalvar: (d: { pesoKg: number; cinturaCm: number | null; observacao: string | null }) => Promise<void>
}) {
  const [peso, setPeso] = useState('')
  const [cintura, setCintura] = useState('')
  const [observacao, setObservacao] = useState('')
  const [estado, setEstado] = useState<'parado' | 'salvando' | 'salvo'>('parado')
  const [erro, setErro] = useState<string | null>(null)

  async function enviar(evento: FormEvent) {
    evento.preventDefault()
    setErro(null)
    const kg = lerNumero(peso)
    const cm = cintura.trim() ? lerNumero(cintura) : null
    if (!Number.isFinite(kg) || (cm !== null && !Number.isFinite(cm))) {
      setErro('Confira os números.')
      return
    }
    setEstado('salvando')
    try {
      await aoSalvar({ pesoKg: kg, cinturaCm: cm, observacao: observacao.trim() || null })
      setEstado('salvo')
      setPeso('')
      setCintura('')
      setObservacao('')
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
      setEstado('parado')
    }
  }

  return (
    <section className={`cartao${pendente ? ' cartao--destaque' : ''}`}>
      <h2>{pendente ? 'Check-in de hoje' : 'Check-in da semana feito'}</h2>
      {!pendente && proximo && (
        <p className="cartao__legenda">Próximo: {formatarDia(`${proximo}T12:00:00`)}. Dá para corrigir o de hoje abaixo.</p>
      )}
      <form className="formulario formulario--largo" onSubmit={enviar}>
        <div className="linha">
          <label className="campo">
            <span className="campo__rotulo">Peso (kg)</span>
            <input
              inputMode="decimal"
              value={peso}
              onChange={(e) => {
                setPeso(e.target.value)
                setEstado('parado')
              }}
              placeholder={pesoAnterior ? formatarNumero(pesoAnterior) : '70,5'}
            />
          </label>
          <label className="campo">
            <span className="campo__rotulo">Cintura (cm, opcional)</span>
            <input inputMode="decimal" value={cintura} onChange={(e) => setCintura(e.target.value)} />
          </label>
        </div>
        <label className="campo">
          <span className="campo__rotulo">Como foi a semana? (opcional)</span>
          <input value={observacao} onChange={(e) => setObservacao(e.target.value)} maxLength={300} />
        </label>
        {erro && <p className="erro">{erro}</p>}
        <button type="submit" className="botao" disabled={!peso.trim() || estado === 'salvando'}>
          {estado === 'salvando' ? 'Salvando…' : estado === 'salvo' ? 'Check-in salvo' : 'Salvar check-in'}
        </button>
      </form>
    </section>
  )
}

function LinhaCheckin({ checkin, aoApagar }: { checkin: CheckinItem; aoApagar: () => Promise<void> }) {
  return (
    <li>
      <span>{formatarDia(`${checkin.data}T12:00:00`)}</span>
      <strong>{formatarNumero(checkin.pesoKg)} kg</strong>
      <span className="detalhe">{checkin.cinturaCm != null ? `${formatarNumero(checkin.cinturaCm)} cm` : ''}</span>
      <button
        type="button"
        className="botao-icone"
        aria-label={`Apagar check-in de ${formatarDia(`${checkin.data}T12:00:00`)}`}
        onClick={() => {
          if (window.confirm('Apagar este check-in?')) void aoApagar()
        }}
      >
        ×
      </button>
    </li>
  )
}

/** Linha do peso ao longo do tempo (SVG simples, sem biblioteca). */
function GraficoPeso({ checkins }: { checkins: CheckinItem[] }) {
  const pontos = [...checkins].reverse()
  const largura = 320
  const altura = 120
  const margem = 12
  const pesos = pontos.map((c) => c.pesoKg)
  const min = Math.min(...pesos) - 0.5
  const max = Math.max(...pesos) + 0.5
  const dias = pontos.map((c) => Date.parse(`${c.data}T12:00:00`))
  const d0 = dias[0]
  const dN = dias[dias.length - 1]
  const x = (d: number) => margem + ((d - d0) / Math.max(1, dN - d0)) * (largura - 2 * margem)
  const y = (p: number) => margem + ((max - p) / (max - min)) * (altura - 2 * margem)
  const caminho = pontos.map((c, i) => `${i === 0 ? 'M' : 'L'}${x(dias[i]).toFixed(1)},${y(c.pesoKg).toFixed(1)}`).join(' ')

  return (
    <section className="cartao">
      <h2>Peso nos check-ins</h2>
      <svg
        className="grafico-peso"
        viewBox={`0 0 ${largura} ${altura}`}
        role="img"
        aria-label={`Peso de ${formatarNumero(pesos[0])} kg para ${formatarNumero(pesos[pesos.length - 1])} kg`}
      >
        <path d={caminho} fill="none" stroke="var(--destaque)" strokeWidth="2.5" strokeLinejoin="round" />
        {pontos.map((c, i) => (
          <circle key={c.id} cx={x(dias[i])} cy={y(c.pesoKg)} r="4" fill="var(--destaque)">
            <title>
              {formatarDia(`${c.data}T12:00:00`)}: {formatarNumero(c.pesoKg)} kg
            </title>
          </circle>
        ))}
      </svg>
      <p className="cartao__legenda">
        {formatarNumero(pesos[0])} kg → {formatarNumero(pesos[pesos.length - 1])} kg
      </p>
    </section>
  )
}
