import { useCallback, useEffect, useState } from 'react'
import {
  buscarTreino,
  ErroApi,
  gerarTreino,
  iniciarSessao,
  listarSessoes,
  type Ficha,
  type ItemFicha,
  type Perfil,
  type PlanoTreino,
  type SessaoResumo,
} from './api'
import { FolhaExercicio } from './FolhaExercicio'
import { formatarDia, formatarNumero, formatarPrescricao, plural } from './formato'
import { navegar } from './rotas'

type Carregado = { plano: PlanoTreino | null; historico: SessaoResumo[] }

/** Aba Treino: a divisão (fichas), o próximo treino, a semana e o histórico. */
export function TelaTreino({ perfil }: { perfil: Perfil }) {
  const [dados, setDados] = useState<Carregado | null>(null)
  const [erro, setErro] = useState<string | null>(null)
  const [aberto, setAberto] = useState<{ slug: string; item?: ItemFicha } | null>(null)
  const [refazendo, setRefazendo] = useState(false)

  const carregar = useCallback(
    () =>
      Promise.all([buscarTreino(), listarSessoes(5)]).then(
        ([plano, historico]) => setDados({ plano, historico }),
        (e: unknown) => setErro(e instanceof Error ? e.message : String(e)),
      ),
    [],
  )

  useEffect(() => {
    void carregar()
  }, [carregar])

  async function comecar(ficha: Ficha) {
    setErro(null)
    try {
      const sessao = await iniciarSessao(ficha.id)
      navegar(`/treino/sessao/${sessao.id}`)
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
    }
  }

  function aoAlterarItem(novo: ItemFicha) {
    setDados((atual) =>
      atual?.plano
        ? {
            ...atual,
            plano: {
              ...atual.plano,
              fichas: atual.plano.fichas.map((f) => ({ ...f, itens: f.itens.map((i) => (i.id === novo.id ? novo : i)) })),
            },
          }
        : atual,
    )
    setAberto({ slug: novo.exercicio.slug, item: novo })
  }

  if (!dados) {
    return (
      <main className="pagina">
        <h1>Treino</h1>
        {erro ? <p className="erro">{erro}</p> : <p className="lema">Carregando…</p>}
      </main>
    )
  }

  const { plano, historico } = dados

  if (!plano || refazendo) {
    return (
      <main className="pagina">
        <header className="pagina__topo">
          <h1>{plano ? 'Refazer o treino' : 'Monte seu treino'}</h1>
          <p className="lema">
            A divisão sai dos dias que você vai à academia; séries e repetições, do seu objetivo.
            {plano && ' O histórico dos treinos feitos continua guardado.'}
          </p>
        </header>
        <MontarTreino
          diasIniciais={perfil.diasAcademiaPorSemana || 3}
          aoMontar={(novo) => {
            setDados({ plano: novo, historico })
            setRefazendo(false)
          }}
          aoCancelar={plano ? () => setRefazendo(false) : undefined}
        />
      </main>
    )
  }

  const proxima = plano.fichas.find((f) => f.id === plano.proximaFichaId) ?? plano.fichas[0]

  return (
    <main className="pagina">
      <header className="pagina__topo">
        <h1>Treino</h1>
        <p className="lema">
          {plano.nome} · {plano.descricao}
        </p>
      </header>

      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}

      {plano.sessaoEmAndamentoId ? (
        <section className="cartao cartao--destaque">
          <h2>Treino em andamento</h2>
          <button type="button" className="botao" onClick={() => navegar(`/treino/sessao/${plano.sessaoEmAndamentoId}`)}>
            Continuar treino
          </button>
        </section>
      ) : (
        proxima && (
          <section className="cartao cartao--destaque">
            <h2>Próximo treino</h2>
            <p className="cartao__titulo">
              <span className="letra">{proxima.letra}</span> {proxima.nome}
            </p>
            <p className="cartao__legenda">{proxima.itens.length} exercícios</p>
            <button type="button" className="botao" onClick={() => void comecar(proxima)}>
              Começar treino {proxima.letra}
            </button>
          </section>
        )
      )}

      <Semana feitos={plano.semana.treinosFeitos} meta={plano.semana.meta} />

      <section className="secao">
        <h2>Suas fichas</h2>
        {plano.fichas.map((ficha) => (
          <details key={ficha.id} className="ficha" open={ficha.id === proxima?.id}>
            <summary>
              <span className="letra">{ficha.letra}</span>
              <span className="ficha__nome">{ficha.nome}</span>
            </summary>
            <ul className="ficha__itens">
              {ficha.itens.map((item) => (
                <li key={item.id}>
                  <button type="button" onClick={() => setAberto({ slug: item.exercicio.slug, item })}>
                    <span className="ficha__exercicio">{item.exercicio.nome}</span>
                    <span className="detalhe">
                      {formatarPrescricao(item.series, item.repsMin, item.repsMax, item.exercicio.medida)} ·{' '}
                      {item.exercicio.musculoNome}
                    </span>
                  </button>
                </li>
              ))}
            </ul>
            {!plano.sessaoEmAndamentoId && (
              <button type="button" className="botao botao--secundario" onClick={() => void comecar(ficha)}>
                Começar treino {ficha.letra}
              </button>
            )}
          </details>
        ))}
      </section>

      <section className="secao">
        <h2>Últimos treinos</h2>
        {historico.length === 0 ? (
          <p className="detalhe">Nenhum treino terminado ainda.</p>
        ) : (
          <ul className="lista-botoes">
            {historico.map((s) => (
              <li key={s.id}>
                <button type="button" onClick={() => navegar(`/treino/sessao/${s.id}`)}>
                  <span>
                    <span className="letra letra--pequena">{s.letra}</span> {formatarDia(s.iniciadaEm)}
                    {!s.finalizadaEm && ' · em andamento'}
                  </span>
                  <span className="detalhe">
                    {plural(s.series, 'série', 'séries')}
                    {s.volumeKg > 0 && ` · ${formatarNumero(s.volumeKg, 0)} kg levantados`}
                  </span>
                </button>
              </li>
            ))}
          </ul>
        )}
      </section>

      {!plano.sessaoEmAndamentoId && (
        <button type="button" className="link" onClick={() => setRefazendo(true)}>
          Refazer o treino
        </button>
      )}

      {aberto && (
        <FolhaExercicio
          slug={aberto.slug}
          item={aberto.item}
          slugsNaFicha={plano.fichas
            .find((f) => f.itens.some((i) => i.id === aberto.item?.id))
            ?.itens.map((i) => i.exercicio.slug)}
          aoFechar={() => setAberto(null)}
          aoAlterarItem={plano.sessaoEmAndamentoId ? undefined : aoAlterarItem}
        />
      )}
    </main>
  )
}

function Semana({ feitos, meta }: { feitos: number; meta: number }) {
  return (
    <section className="cartao semana" aria-label={`Esta semana: ${feitos} de ${meta} treinos`}>
      <h2>Esta semana</h2>
      <div className="semana__bolinhas">
        {Array.from({ length: Math.max(meta, feitos) }, (_, i) => (
          <span key={i} className={`bolinha${i < feitos ? ' bolinha--feita' : ''}`} />
        ))}
      </div>
      <p className="cartao__legenda">
        {feitos} de {meta} treinos{feitos >= meta && meta > 0 ? ' · meta da semana cumprida!' : ''}
      </p>
    </section>
  )
}

function MontarTreino({
  diasIniciais,
  aoMontar,
  aoCancelar,
}: {
  diasIniciais: number
  aoMontar: (p: PlanoTreino) => void
  aoCancelar?: () => void
}) {
  const [dias, setDias] = useState(diasIniciais)
  const [enviando, setEnviando] = useState(false)
  const [erro, setErro] = useState<string | null>(null)

  async function montar() {
    setEnviando(true)
    setErro(null)
    try {
      aoMontar(await gerarTreino(dias))
    } catch (e) {
      setErro(e instanceof ErroApi || e instanceof Error ? e.message : String(e))
    } finally {
      setEnviando(false)
    }
  }

  return (
    <div className="formulario formulario--largo">
      <label className="campo">
        <span className="campo__rotulo">Quantos dias por semana você vai treinar?</span>
        <select value={dias} onChange={(e) => setDias(Number(e.target.value))}>
          {[1, 2, 3, 4, 5, 6, 7].map((d) => (
            <option key={d} value={d}>
              {d} dia{d > 1 ? 's' : ''}
            </option>
          ))}
        </select>
      </label>
      {erro && <p className="erro">{erro}</p>}
      <button type="button" className="botao" onClick={() => void montar()} disabled={enviando}>
        {enviando ? 'Montando…' : 'Montar treino'}
      </button>
      {aoCancelar && (
        <button type="button" className="link" onClick={aoCancelar}>
          Cancelar
        </button>
      )}
    </div>
  )
}
