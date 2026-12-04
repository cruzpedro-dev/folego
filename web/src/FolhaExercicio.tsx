import { useEffect, useState } from 'react'
import {
  atualizarItem,
  buscarAlternativas,
  buscarExercicio,
  buscarProgresso,
  type ExercicioDetalhe,
  type ExercicioResumo,
  type ItemFicha,
  type PontoProgresso,
} from './api'
import { formatarDia, formatarNumero, formatarPrescricao } from './formato'

type Props = {
  slug: string
  /** Se veio de uma ficha, dá para trocar o exercício e ajustar séries e repetições. */
  item?: ItemFicha
  /** Exercícios que já estão na ficha (não aparecem como opção de troca). */
  slugsNaFicha?: string[]
  aoFechar: () => void
  aoAlterarItem?: (item: ItemFicha) => void
}

type Dados = { detalhe: ExercicioDetalhe; progresso: PontoProgresso[]; alternativas: ExercicioResumo[] }

/** Painel por cima da tela: como fazer, progresso e (na ficha) trocar ou ajustar o exercício. */
export function FolhaExercicio({ slug, item, slugsNaFicha = [], aoFechar, aoAlterarItem }: Props) {
  const [dados, setDados] = useState<{ slug: string; valor?: Dados; erro?: string } | null>(null)
  const [editando, setEditando] = useState(false)

  useEffect(() => {
    let ativo = true
    Promise.all([buscarExercicio(slug), buscarProgresso(slug), item ? buscarAlternativas(slug) : Promise.resolve([])]).then(
      ([detalhe, progresso, alternativas]) => ativo && setDados({ slug, valor: { detalhe, progresso, alternativas } }),
      (e: unknown) => ativo && setDados({ slug, erro: e instanceof Error ? e.message : String(e) }),
    )
    return () => {
      ativo = false
    }
  }, [slug, item])

  useEffect(() => {
    const aoTeclar = (e: KeyboardEvent) => e.key === 'Escape' && aoFechar()
    window.addEventListener('keydown', aoTeclar)
    return () => window.removeEventListener('keydown', aoTeclar)
  }, [aoFechar])

  const atual = dados?.slug === slug ? dados : null
  const d = atual?.valor
  const alternativas = d?.alternativas.filter((a) => !slugsNaFicha.includes(a.slug)) ?? []

  async function trocar(alternativa: ExercicioResumo) {
    if (!item || !aoAlterarItem) return
    // Trocar entre exercício por repetições e por tempo muda a faixa.
    const mesmaMedida = alternativa.medida === item.exercicio.medida
    const faixa = mesmaMedida
      ? { series: item.series, repsMin: item.repsMin, repsMax: item.repsMax, descansoSeg: item.descansoSeg }
      : alternativa.medida === 'Segundos'
        ? { series: 3, repsMin: 30, repsMax: 45, descansoSeg: 45 }
        : { series: 3, repsMin: 10, repsMax: 15, descansoSeg: 60 }
    aoAlterarItem(await atualizarItem(item.id, { exercicioSlug: alternativa.slug, ...faixa }))
  }

  return (
    <div className="folha__fundo" onClick={aoFechar}>
      <section className="folha" role="dialog" aria-modal="true" aria-labelledby="folha-titulo" onClick={(e) => e.stopPropagation()}>
        <header className="folha__topo">
          <div>
            <h2 id="folha-titulo">{d?.detalhe.nome ?? item?.exercicio.nome ?? 'Exercício'}</h2>
            {d && (
              <p className="detalhe">
                {d.detalhe.musculoNome}
                {d.detalhe.musculosSecundarios.length > 0 && ` · também ${d.detalhe.musculosSecundarios.join(', ').toLowerCase()}`}
                {' · '}
                {d.detalhe.equipamentoNome}
              </p>
            )}
          </div>
          <button type="button" className="botao-icone" onClick={aoFechar} aria-label="Fechar">
            ×
          </button>
        </header>

        {!atual && <p className="lema">Carregando…</p>}
        {atual?.erro && <p className="erro">{atual.erro}</p>}

        {d && (
          <>
            {item && (
              <div className="folha__bloco">
                <h3>Na sua ficha</h3>
                {editando && aoAlterarItem ? (
                  <AjustarItem
                    item={item}
                    aoSalvar={(novo) => {
                      aoAlterarItem(novo)
                      setEditando(false)
                    }}
                    aoCancelar={() => setEditando(false)}
                  />
                ) : (
                  <p className="linha-acao">
                    <span>
                      {formatarPrescricao(item.series, item.repsMin, item.repsMax, item.exercicio.medida)} · descanso{' '}
                      {item.descansoSeg} s
                    </span>
                    {aoAlterarItem && (
                      <button type="button" className="link" onClick={() => setEditando(true)}>
                        Ajustar
                      </button>
                    )}
                  </p>
                )}
              </div>
            )}

            <div className="folha__bloco">
              <h3>Como fazer</h3>
              <ol className="passos">
                {d.detalhe.execucao.map((passo) => (
                  <li key={passo}>{passo}</li>
                ))}
              </ol>
              <p className="dica">{d.detalhe.dica}</p>
            </div>

            <div className="folha__bloco">
              <h3>Seu progresso</h3>
              {d.progresso.length === 0 ? (
                <p className="detalhe">Ainda não há treinos terminados com este exercício.</p>
              ) : (
                <ul className="lista-simples">
                  {d.progresso
                    .slice(-6)
                    .reverse()
                    .map((p) => (
                      <li key={p.sessaoId}>
                        <span>{formatarDia(p.data)}</span>
                        <strong>
                          {d.detalhe.usaCarga
                            ? `${formatarNumero(p.cargaMaxKg)} kg × ${p.repsNaCargaMax}`
                            : `${p.repsNaCargaMax}${d.detalhe.medida === 'Segundos' ? ' s' : ' repetições'}`}
                        </strong>
                        <span className="detalhe">{p.series} séries</span>
                      </li>
                    ))}
                </ul>
              )}
            </div>

            {item && aoAlterarItem && alternativas.length > 0 && (
              <div className="folha__bloco">
                <h3>Trocar por</h3>
                <ul className="lista-botoes">
                  {alternativas.map((a) => (
                    <li key={a.slug}>
                      <button type="button" onClick={() => void trocar(a)}>
                        <span>{a.nome}</span>
                        <span className="detalhe">{a.equipamentoNome}</span>
                      </button>
                    </li>
                  ))}
                </ul>
              </div>
            )}
          </>
        )}
      </section>
    </div>
  )
}

function AjustarItem({ item, aoSalvar, aoCancelar }: { item: ItemFicha; aoSalvar: (i: ItemFicha) => void; aoCancelar: () => void }) {
  const [series, setSeries] = useState(String(item.series))
  const [repsMin, setRepsMin] = useState(String(item.repsMin))
  const [repsMax, setRepsMax] = useState(String(item.repsMax))
  const [descanso, setDescanso] = useState(String(item.descansoSeg))
  const [erro, setErro] = useState<string | null>(null)
  const segundos = item.exercicio.medida === 'Segundos'

  async function salvar() {
    setErro(null)
    try {
      aoSalvar(
        await atualizarItem(item.id, {
          exercicioSlug: item.exercicio.slug,
          series: Number(series),
          repsMin: Number(repsMin),
          repsMax: Number(repsMax),
          descansoSeg: Number(descanso),
        }),
      )
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
    }
  }

  return (
    <div className="ajuste">
      <div className="ajuste__campos">
        <label className="campo">
          <span className="campo__rotulo">Séries</span>
          <input inputMode="numeric" value={series} onChange={(e) => setSeries(e.target.value)} />
        </label>
        <label className="campo">
          <span className="campo__rotulo">{segundos ? 'Mín. (s)' : 'Reps mín.'}</span>
          <input inputMode="numeric" value={repsMin} onChange={(e) => setRepsMin(e.target.value)} />
        </label>
        <label className="campo">
          <span className="campo__rotulo">{segundos ? 'Máx. (s)' : 'Reps máx.'}</span>
          <input inputMode="numeric" value={repsMax} onChange={(e) => setRepsMax(e.target.value)} />
        </label>
        <label className="campo">
          <span className="campo__rotulo">Descanso (s)</span>
          <input inputMode="numeric" value={descanso} onChange={(e) => setDescanso(e.target.value)} />
        </label>
      </div>
      {erro && <p className="erro">{erro}</p>}
      <div className="ajuste__acoes">
        <button type="button" className="botao" onClick={() => void salvar()}>
          Salvar
        </button>
        <button type="button" className="link" onClick={aoCancelar}>
          Cancelar
        </button>
      </div>
    </div>
  )
}
