import { useCallback, useEffect, useState, type FormEvent } from 'react'
import {
  apagarSerie,
  buscarSessao,
  descartarSessao,
  finalizarSessao,
  registrarSerie,
  type ExercicioSessao,
  type Sessao,
} from './api'
import { Descanso } from './Descanso'
import { FolhaExercicio } from './FolhaExercicio'
import { formatarDia, formatarDuracao, formatarNumero, formatarPrescricao, lerNumero, plural } from './formato'
import { navegar } from './rotas'

/** Um dia de treino: registrar séries, ver a sugestão de carga, descansar e terminar. */
export function TelaSessao({ id }: { id: number }) {
  const [sessao, setSessao] = useState<Sessao | null>(null)
  const [erro, setErro] = useState<string | null>(null)
  const [descanso, setDescanso] = useState<{ fimEm: number; total: number } | null>(null)
  const [aberto, setAberto] = useState<string | null>(null)
  const [terminando, setTerminando] = useState(false)

  const carregar = useCallback(
    () =>
      buscarSessao(id).then(setSessao, (e: unknown) => setErro(e instanceof Error ? e.message : String(e))),
    [id],
  )

  useEffect(() => {
    void carregar()
  }, [carregar])

  if (!sessao) {
    return (
      <main className="pagina">
        {erro ? <p className="erro">{erro}</p> : <p className="lema">Carregando…</p>}
        <button type="button" className="link" onClick={() => navegar('/treino')}>
          Voltar ao treino
        </button>
      </main>
    )
  }

  const aberta = sessao.finalizadaEm === null
  const totalSeries = sessao.exercicios.reduce((soma, e) => soma + e.feitas.length, 0)
  const volume = sessao.exercicios.reduce(
    (soma, e) => soma + e.feitas.reduce((s, f) => s + f.cargaKg * f.repeticoes, 0),
    0,
  )

  async function aoRegistrar(ex: ExercicioSessao, carga: number, reps: number) {
    setErro(null)
    try {
      await registrarSerie(sessao!.id, ex.exercicio.slug, carga, reps)
      await carregar()
      if (ex.descansoSeg > 0) setDescanso({ fimEm: Date.now() + ex.descansoSeg * 1000, total: ex.descansoSeg })
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
      throw e
    }
  }

  async function aoApagar(serieId: number) {
    setErro(null)
    try {
      await apagarSerie(sessao!.id, serieId)
      await carregar()
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
    }
  }

  async function terminar() {
    setTerminando(true)
    setErro(null)
    try {
      setSessao(await finalizarSessao(sessao!.id))
      setDescanso(null)
      window.scrollTo(0, 0)
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
    } finally {
      setTerminando(false)
    }
  }

  async function descartar() {
    if (!window.confirm('Descartar este treino? As séries registradas serão apagadas.')) return
    try {
      await descartarSessao(sessao!.id)
      navegar('/treino')
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
    }
  }

  return (
    <main className={`pagina${descanso ? ' pagina--com-descanso' : ''}`}>
      <header className="pagina__topo">
        <button type="button" className="link link--voltar" onClick={() => navegar('/treino')}>
          ← Treino
        </button>
        <h1>
          <span className="letra">{sessao.letra}</span> {sessao.nomeFicha}
        </h1>
        <p className="lema">
          {aberta ? <Cronometro desde={sessao.iniciadaEm} /> : `Feito em ${formatarDia(sessao.iniciadaEm)}`}
          {' · '}
          {plural(totalSeries, 'série', 'séries')}
          {volume > 0 && ` · ${formatarNumero(volume, 0)} kg levantados`}
        </p>
      </header>

      {!aberta && (
        <section className="cartao cartao--destaque" role="status">
          <h2>Treino terminado!</h2>
          <p>
            {plural(totalSeries, 'série', 'séries')} em{' '}
            {plural(sessao.exercicios.filter((e) => e.feitas.length > 0).length, 'exercício', 'exercícios')}
            {sessao.finalizadaEm &&
              `, em ${formatarDuracao((Date.parse(sessao.finalizadaEm) - Date.parse(sessao.iniciadaEm)) / 1000)}`}
            .
          </p>
        </section>
      )}

      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}

      {/* Treino terminado mostra só o que foi feito. */}
      {sessao.exercicios.filter((ex) => aberta || ex.feitas.length > 0).map((ex) => (
        <CartaoExercicio
          key={ex.exercicio.slug}
          ex={ex}
          aberta={aberta}
          aoRegistrar={(carga, reps) => aoRegistrar(ex, carga, reps)}
          aoApagar={aoApagar}
          aoVerComoFazer={() => setAberto(ex.exercicio.slug)}
        />
      ))}

      {aberta && (
        <div className="acoes">
          <button type="button" className="botao" onClick={() => void terminar()} disabled={terminando || totalSeries === 0}>
            {terminando ? 'Salvando…' : 'Terminar treino'}
          </button>
          {totalSeries === 0 && <p className="detalhe">Registre pelo menos uma série para terminar.</p>}
          <button type="button" className="link" onClick={() => void descartar()}>
            Descartar treino
          </button>
        </div>
      )}

      {!aberta && (
        <button type="button" className="botao botao--secundario" onClick={() => navegar('/treino')}>
          Voltar ao treino
        </button>
      )}

      {descanso && aberta && (
        <Descanso
          fimEm={descanso.fimEm}
          total={descanso.total}
          aoMudarFim={(fimEm) => setDescanso({ fimEm, total: descanso.total + 15 })}
          aoFechar={() => setDescanso(null)}
        />
      )}

      {aberto && <FolhaExercicio slug={aberto} aoFechar={() => setAberto(null)} />}
    </main>
  )
}

function Cronometro({ desde }: { desde: string }) {
  const [agora, setAgora] = useState(() => Date.now())
  useEffect(() => {
    const relogio = window.setInterval(() => setAgora(Date.now()), 1000)
    return () => window.clearInterval(relogio)
  }, [])
  return <span>{formatarDuracao((agora - Date.parse(desde)) / 1000)}</span>
}

type CartaoProps = {
  ex: ExercicioSessao
  aberta: boolean
  aoRegistrar: (carga: number, reps: number) => Promise<void>
  aoApagar: (serieId: number) => Promise<void>
  aoVerComoFazer: () => void
}

function CartaoExercicio({ ex, aberta, aoRegistrar, aoApagar, aoVerComoFazer }: CartaoProps) {
  const { exercicio, feitas } = ex
  const segundos = exercicio.medida === 'Segundos'
  const completo = feitas.length >= ex.series

  // Carga inicial: a sugestão; depois da 1ª série, a última carga usada.
  const cargaInicial = feitas.at(-1)?.cargaKg ?? ex.sugestao.cargaKg
  const [carga, setCarga] = useState(cargaInicial != null ? formatarNumero(cargaInicial, 2) : '')
  const [reps, setReps] = useState('')
  const [enviando, setEnviando] = useState(false)

  async function enviar(evento: FormEvent) {
    evento.preventDefault()
    const n = Math.round(lerNumero(reps))
    const kg = exercicio.usaCarga ? lerNumero(carga || '0') : 0
    if (!Number.isFinite(n) || n < 1 || !Number.isFinite(kg) || kg < 0) return
    setEnviando(true)
    try {
      await aoRegistrar(kg, n)
      setReps('')
    } catch {
      // o erro já aparece no topo da tela
    } finally {
      setEnviando(false)
    }
  }

  return (
    <section className={`cartao exercicio${completo ? ' exercicio--completo' : ''}`}>
      <header className="exercicio__topo">
        <div>
          <h2 className="exercicio__nome">{exercicio.nome}</h2>
          <p className="detalhe">
            {formatarPrescricao(ex.series, ex.repsMin, ex.repsMax, exercicio.medida)} · {exercicio.musculoNome}
            {ex.itemId === null && ' · fora da ficha'}
          </p>
        </div>
        <span className="exercicio__contagem" aria-label={`${feitas.length} de ${ex.series} séries`}>
          {feitas.length}/{ex.series}
        </span>
      </header>

      {aberta && (
        <p className={`sugestao sugestao--${ex.sugestao.tipo.toLowerCase()}`}>{ex.sugestao.mensagem}</p>
      )}

      {ex.ultimaVez.length > 0 && (
        <p className="detalhe">
          Última vez{ex.ultimaVezEm && ` (${formatarDia(ex.ultimaVezEm)})`}:{' '}
          {ex.ultimaVez
            .map((s) => (exercicio.usaCarga ? `${formatarNumero(s.cargaKg, 2)} kg × ${s.repeticoes}` : `${s.repeticoes}${segundos ? ' s' : ''}`))
            .join(' · ')}
        </p>
      )}

      {feitas.length > 0 && (
        <ol className="series">
          {feitas.map((s) => (
            <li key={s.id}>
              <span className="series__numero">{s.ordem}</span>
              <span>
                {exercicio.usaCarga && `${formatarNumero(s.cargaKg, 2)} kg × `}
                {s.repeticoes}
                {segundos ? ' s' : exercicio.usaCarga ? '' : ' repetições'}
              </span>
              {aberta && (
                <button type="button" className="botao-icone" onClick={() => void aoApagar(s.id)} aria-label={`Apagar série ${s.ordem}`}>
                  ×
                </button>
              )}
            </li>
          ))}
        </ol>
      )}

      {aberta && (
        <form className="nova-serie" onSubmit={enviar}>
          {exercicio.usaCarga && (
            <label className="campo">
              <span className="campo__rotulo">Carga (kg)</span>
              <input inputMode="decimal" value={carga} onChange={(e) => setCarga(e.target.value)} placeholder="0" />
            </label>
          )}
          <label className="campo">
            <span className="campo__rotulo">{segundos ? 'Segundos' : 'Repetições'}</span>
            <input
              inputMode="numeric"
              value={reps}
              onChange={(e) => setReps(e.target.value)}
              placeholder={`${ex.repsMin}–${ex.repsMax}`}
              aria-label={`${segundos ? 'Segundos' : 'Repetições'} da série ${feitas.length + 1}`}
            />
          </label>
          <button type="submit" className="botao" disabled={enviando || !reps.trim()}>
            {enviando ? '…' : `Série ${feitas.length + 1}`}
          </button>
        </form>
      )}

      <button type="button" className="link link--pequeno" onClick={aoVerComoFazer}>
        Como fazer
      </button>
    </section>
  )
}
