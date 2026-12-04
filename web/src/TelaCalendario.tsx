import { useEffect, useState } from 'react'
import { buscarCalendario, type CalendarioMes, type DiaCalendario } from './api'
import { formatarNumero, plural } from './formato'
import { navegar } from './rotas'

const SEMANA = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb']

function mesAtual() {
  const d = new Date()
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`
}

function somarMes(mes: string, n: number) {
  const [a, m] = mes.split('-').map(Number)
  const d = new Date(a, m - 1 + n, 1)
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`
}

const nomeMes = (mes: string) =>
  new Date(`${mes}-01T12:00:00`).toLocaleDateString('pt-BR', { month: 'long', year: 'numeric' })

function descreverDia(d: DiaCalendario) {
  const partes = [
    d.treinos > 0 && `treino ${d.letrasTreino.join(', ')}`,
    d.checkin && 'check-in',
    d.bateuAgua && 'meta de água',
    d.kcal != null && `${d.kcal} kcal`,
  ].filter(Boolean)
  return partes.length ? partes.join(', ') : 'nada registrado'
}

/** Calendário do mês: treinos, check-ins, água e calorias em cada dia. */
export function TelaCalendario() {
  const [hojeMes] = useState(mesAtual)
  const [mes, setMes] = useState(hojeMes)
  const [dados, setDados] = useState<CalendarioMes | null>(null)
  const [erro, setErro] = useState<string | null>(null)
  const [escolhido, setEscolhido] = useState<string | null>(null)

  useEffect(() => {
    let ativo = true
    buscarCalendario(mes).then(
      (d) => ativo && setDados(d),
      (e: unknown) => ativo && setErro(e instanceof Error ? e.message : String(e)),
    )
    return () => {
      ativo = false
    }
  }, [mes])

  const atual = dados?.mes === mes ? dados : null
  const vazios = atual ? new Date(`${atual.dias[0].data}T12:00:00`).getDay() : 0
  const dia = atual?.dias.find((d) => d.data === (escolhido ?? atual.hoje))

  return (
    <main className="pagina">
      <header className="pagina__topo">
        <button type="button" className="link link--voltar" onClick={() => navegar('/')}>
          ← Início
        </button>
        <h1>Calendário</h1>
        <div className="navegar-dia">
          <button type="button" className="botao-icone" onClick={() => setMes(somarMes(mes, -1))} aria-label="Mês anterior">
            ‹
          </button>
          <span className="navegar-dia__nome">{nomeMes(mes)}</span>
          <button
            type="button"
            className="botao-icone"
            onClick={() => setMes(somarMes(mes, 1))}
            disabled={mes >= hojeMes}
            aria-label="Próximo mês"
          >
            ›
          </button>
        </div>
      </header>

      {erro && <p className="erro">{erro}</p>}
      {!atual ? (
        <p className="lema">Carregando…</p>
      ) : (
        <>
          <p className="lema">
            {plural(atual.resumo.treinos, 'treino', 'treinos')} · {plural(atual.resumo.checkins, 'check-in', 'check-ins')} ·{' '}
            {plural(atual.resumo.diasMetaAgua, 'dia', 'dias')} na meta de água
          </p>

          <div className="calendario" role="grid" aria-label={`Calendário de ${nomeMes(mes)}`}>
            {SEMANA.map((s) => (
              <span key={s} className="calendario__semana" role="columnheader">
                {s}
              </span>
            ))}
            {Array.from({ length: vazios }, (_, i) => (
              <span key={`v${i}`} />
            ))}
            {atual.dias.map((d) => {
              const futuro = d.data > atual.hoje
              return (
                <button
                  key={d.data}
                  type="button"
                  role="gridcell"
                  className={`calendario__dia${d.data === atual.hoje ? ' calendario__dia--hoje' : ''}${d.data === dia?.data ? ' calendario__dia--escolhido' : ''}`}
                  disabled={futuro}
                  onClick={() => setEscolhido(d.data)}
                  aria-label={`Dia ${Number(d.data.slice(8))}: ${descreverDia(d)}`}
                >
                  <span className="calendario__numero">{Number(d.data.slice(8))}</span>
                  <span className="calendario__marcas" aria-hidden="true">
                    {d.treinos > 0 && <span className="marca marca--treino" />}
                    {d.checkin && <span className="marca marca--checkin" />}
                    {d.bateuAgua && <span className="marca marca--agua" />}
                  </span>
                  {d.kcal != null && <span className="calendario__kcal">{formatarNumero(d.kcal, 0)}</span>}
                </button>
              )
            })}
          </div>

          <p className="legenda">
            <span className="marca marca--treino" /> treino <span className="marca marca--checkin" /> check-in{' '}
            <span className="marca marca--agua" /> meta de água · número = kcal do diário
          </p>

          {dia && (
            <section className="cartao">
              <h2>{new Date(`${dia.data}T12:00:00`).toLocaleDateString('pt-BR', { weekday: 'long', day: 'numeric', month: 'long' })}</h2>
              <ul className="lista-simples">
                <li>
                  <span>Treino</span>
                  <strong>{dia.treinos > 0 ? dia.letrasTreino.map((l) => `Treino ${l}`).join(', ') : '—'}</strong>
                </li>
                <li>
                  <span>Água</span>
                  <strong>
                    {formatarNumero(dia.aguaMl / 1000, 2)} de {formatarNumero(atual.metaAguaMl / 1000, 2)} L
                  </strong>
                </li>
                <li>
                  <span>Calorias</span>
                  <strong>
                    {dia.kcal != null ? `${formatarNumero(dia.kcal, 0)} kcal` : '—'}
                    {dia.kcal != null && atual.metaKcal && ` de ${formatarNumero(atual.metaKcal, 0)}`}
                  </strong>
                </li>
                <li>
                  <span>Sono</span>
                  <strong>{dia.sonoHoras != null ? `${formatarNumero(dia.sonoHoras)} h` : '—'}</strong>
                </li>
                <li>
                  <span>Passos</span>
                  <strong>{dia.passos != null ? dia.passos.toLocaleString('pt-BR') : '—'}</strong>
                </li>
                <li>
                  <span>Check-in</span>
                  <strong>{dia.checkin ? 'Feito' : '—'}</strong>
                </li>
              </ul>
            </section>
          )}
        </>
      )}
    </main>
  )
}
