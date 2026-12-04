import { useEffect, useState, type FormEvent } from 'react'
import { adicionarAgua, buscarHabitos, salvarDia, type Habitos } from './api'
import { formatarNumero, lerNumero, plural } from './formato'

const DIAS_SEMANA = ['D', 'S', 'T', 'Q', 'Q', 'S', 'S']

/** Água (com copos rápidos), sono e passos de hoje, mais a semana de água. */
export function CartaoHabitos() {
  const [habitos, setHabitos] = useState<Habitos | null>(null)
  const [erro, setErro] = useState<string | null>(null)

  useEffect(() => {
    let ativo = true
    buscarHabitos().then(
      (h) => ativo && setHabitos(h),
      (e: unknown) => ativo && setErro(e instanceof Error ? e.message : String(e)),
    )
    return () => {
      ativo = false
    }
  }, [])

  async function agua(ml: number) {
    setErro(null)
    try {
      setHabitos(await adicionarAgua(ml))
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
    }
  }

  if (!habitos) return erro ? <p className="erro">{erro}</p> : null

  const { dia, metas } = habitos
  const fracao = Math.min(1, dia.aguaMl / metas.aguaMl)
  const bateu = dia.aguaMl >= metas.aguaMl

  return (
    <>
      <section className="cartao habitos" aria-labelledby="titulo-agua">
        <div className="habitos__topo">
          <h2 id="titulo-agua">Água hoje</h2>
          {habitos.sequenciaAgua > 0 && (
            <span className="selo">{plural(habitos.sequenciaAgua, 'dia seguido', 'dias seguidos')} na meta</span>
          )}
        </div>
        <p className="cartao__numero">
          {formatarNumero(dia.aguaMl / 1000, 2)}{' '}
          <span className="cartao__unidade">de {formatarNumero(metas.aguaMl / 1000, 2)} litros</span>
        </p>
        <div
          className="progresso"
          role="progressbar"
          aria-valuemin={0}
          aria-valuemax={metas.aguaMl}
          aria-valuenow={dia.aguaMl}
          aria-label="Água de hoje"
        >
          <span className={`progresso__barra${bateu ? ' progresso__barra--cheia' : ''}`} style={{ transform: `scaleX(${fracao})` }} />
        </div>
        <div className="habitos__botoes">
          <button type="button" className="botao botao--secundario" onClick={() => void agua(250)} aria-label="Mais um copo, 250 ml">
            + 250 ml
          </button>
          <button type="button" className="botao botao--secundario" onClick={() => void agua(500)} aria-label="Mais uma garrafa, 500 ml">
            + 500 ml
          </button>
          <button
            type="button"
            className="link link--pequeno"
            onClick={() => void agua(-250)}
            disabled={dia.aguaMl === 0}
          >
            Desfazer 250 ml
          </button>
        </div>

        <div className="semana-agua" aria-label="Água nos últimos 7 dias">
          {habitos.ultimos7Dias.map((d) => {
            const altura = Math.min(1, d.aguaMl / metas.aguaMl)
            const diaSemana = DIAS_SEMANA[new Date(`${d.data}T12:00:00`).getDay()]
            return (
              <div key={d.data} className="semana-agua__dia" title={`${formatarNumero(d.aguaMl / 1000, 2)} L`}>
                <span className="semana-agua__coluna">
                  <span
                    className={`semana-agua__valor${d.aguaMl >= metas.aguaMl ? ' semana-agua__valor--meta' : ''}`}
                    style={{ transform: `scaleY(${altura})` }}
                  />
                </span>
                <span className={`semana-agua__rotulo${d.data === habitos.hoje ? ' semana-agua__rotulo--hoje' : ''}`}>
                  {diaSemana}
                </span>
              </div>
            )
          })}
        </div>
        {erro && <p className="erro">{erro}</p>}
      </section>

      <SonoPassos habitos={habitos} aoSalvar={setHabitos} />
    </>
  )
}

function SonoPassos({ habitos, aoSalvar }: { habitos: Habitos; aoSalvar: (h: Habitos) => void }) {
  const { dia, metas } = habitos
  const [sono, setSono] = useState(dia.sonoHoras != null ? formatarNumero(dia.sonoHoras) : '')
  const [passos, setPassos] = useState(dia.passos != null ? String(dia.passos) : '')
  const [estado, setEstado] = useState<'parado' | 'salvando' | 'salvo'>('parado')
  const [erro, setErro] = useState<string | null>(null)

  async function salvar(evento: FormEvent) {
    evento.preventDefault()
    setErro(null)
    const horas = sono.trim() ? lerNumero(sono) : null
    const qtdPassos = passos.trim() ? Math.round(lerNumero(passos.replace(/\./g, ''))) : null
    if ((horas !== null && !Number.isFinite(horas)) || (qtdPassos !== null && !Number.isFinite(qtdPassos))) {
      setErro('Confira os números.')
      return
    }
    setEstado('salvando')
    try {
      aoSalvar(await salvarDia(habitos.hoje, horas, qtdPassos))
      setEstado('salvo')
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
      setEstado('parado')
    }
  }

  return (
    <section className="cartao" aria-labelledby="titulo-sono">
      <h2 id="titulo-sono">Sono e passos de hoje</h2>
      <form className="sono-passos" onSubmit={salvar}>
        <label className="campo">
          <span className="campo__rotulo">Dormi (horas)</span>
          <input
            inputMode="decimal"
            value={sono}
            onChange={(e) => {
              setSono(e.target.value)
              setEstado('parado')
            }}
            placeholder={`meta: ${metas.sonoHoras}`}
          />
        </label>
        <label className="campo">
          <span className="campo__rotulo">Passos</span>
          <input
            inputMode="numeric"
            value={passos}
            onChange={(e) => {
              setPassos(e.target.value)
              setEstado('parado')
            }}
            placeholder={`meta: ${metas.passos.toLocaleString('pt-BR')}`}
          />
        </label>
        <button type="submit" className="botao" disabled={estado === 'salvando'}>
          {estado === 'salvo' ? 'Salvo' : estado === 'salvando' ? '…' : 'Salvar'}
        </button>
      </form>
      {erro && <p className="erro">{erro}</p>}
    </section>
  )
}
