import { useCallback, useEffect, useState, type FormEvent } from 'react'
import {
  apagarFavorita,
  apagarRegistro,
  atualizarRegistro,
  buscarDiario,
  favoritaDoDiario,
  listarFavoritas,
  registrarAlimento,
  registrarCardapio,
  usarFavorita,
  type Diario,
  type Favorita,
  type ItemDiario,
  type Refeicao,
  type RefeicaoDiario,
} from './api'
import { FolhaAdicionarAlimento } from './FolhaAdicionarAlimento'
import { formatarNumero, lerNumero } from './formato'
import { navegar } from './rotas'
import { SugestaoCardapio } from './SugestaoCardapio'

const NOMES_REFEICAO: Record<Refeicao, string> = {
  CafeDaManha: 'Café da manhã',
  Almoco: 'Almoço',
  Lanche: 'Lanche',
  Jantar: 'Jantar',
  Ceia: 'Ceia',
}

/** Refeição mais provável pela hora (para o botão de registrar favorita). */
function refeicaoDaHora(): Refeicao {
  const h = new Date().getHours()
  if (h < 10) return 'CafeDaManha'
  if (h < 15) return 'Almoco'
  if (h < 18) return 'Lanche'
  if (h < 22) return 'Jantar'
  return 'Ceia'
}

const iso = (d: Date) =>
  `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`

function somarDias(data: string, dias: number) {
  const d = new Date(`${data}T12:00:00`)
  d.setDate(d.getDate() + dias)
  return iso(d)
}

function nomeDoDia(data: string, hoje: string) {
  if (data === hoje) return 'Hoje'
  if (data === somarDias(hoje, -1)) return 'Ontem'
  return new Date(`${data}T12:00:00`).toLocaleDateString('pt-BR', { weekday: 'long', day: '2-digit', month: '2-digit' })
}

/** Aba Alimentação: diário do dia (TACO), metas do plano e refeições favoritas. */
export function TelaAlimentacao() {
  const [hoje] = useState(() => iso(new Date()))
  const [data, setData] = useState(hoje)
  const [diario, setDiario] = useState<Diario | null>(null)
  const [favoritas, setFavoritas] = useState<Favorita[]>([])
  const [erro, setErro] = useState<string | null>(null)
  const [adicionando, setAdicionando] = useState<Refeicao | null>(null)

  const falhar = useCallback((e: unknown) => setErro(e instanceof Error ? e.message : String(e)), [])

  useEffect(() => {
    let ativo = true
    buscarDiario(data).then(
      (d) => ativo && setDiario(d),
      (e: unknown) => ativo && falhar(e),
    )
    return () => {
      ativo = false
    }
  }, [data, falhar])

  useEffect(() => {
    listarFavoritas().then(setFavoritas, falhar)
  }, [falhar])

  function mudarDia(novo: string) {
    setErro(null)
    setData(novo)
  }

  // O diário mostrado é sempre o do dia escolhido (evita piscar o dia anterior).
  const atual = diario?.data === data ? diario : null

  async function acao(promessa: Promise<Diario>) {
    setErro(null)
    try {
      setDiario(await promessa)
    } catch (e) {
      falhar(e)
      throw e
    }
  }

  return (
    <main className="pagina">
      <header className="pagina__topo">
        <div className="pagina__topo--linha">
          <h1>Alimentação</h1>
          <button type="button" className="botao botao--secundario botao--pequeno" onClick={() => navegar('/receitas')}>
            Receitas fit
          </button>
        </div>
        <div className="navegar-dia">
          <button type="button" className="botao-icone" onClick={() => mudarDia(somarDias(data, -1))} aria-label="Dia anterior">
            ‹
          </button>
          <span className="navegar-dia__nome">{nomeDoDia(data, hoje)}</span>
          <button
            type="button"
            className="botao-icone"
            onClick={() => mudarDia(somarDias(data, 1))}
            disabled={data >= hoje}
            aria-label="Próximo dia"
          >
            ›
          </button>
        </div>
      </header>

      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}

      {!atual ? (
        <p className="lema">Carregando…</p>
      ) : (
        <>
          <ResumoDia diario={atual} />

          <SugestaoCardapio key={data} data={data} aoUsar={(refeicao) => acao(registrarCardapio(data, refeicao))} />

          {atual.refeicoes.map((r) => (
            <SecaoRefeicao
              key={r.refeicao}
              refeicao={r}
              data={data}
              aoAdicionar={() => setAdicionando(r.refeicao)}
              aoAtualizar={(item, gramas) => acao(atualizarRegistro(item.id, item.refeicao, gramas))}
              aoApagar={(item) => acao(apagarRegistro(item.id))}
              aoFavoritar={async (nome) => {
                const nova = await favoritaDoDiario(nome, data, r.refeicao)
                setFavoritas((atuais) => [...atuais, nova].sort((a, b) => a.nome.localeCompare(b.nome)))
              }}
            />
          ))}

          <Favoritas
            favoritas={favoritas}
            aoUsar={(f, refeicao) => acao(usarFavorita(f.id, data, refeicao))}
            aoApagar={async (f) => {
              await apagarFavorita(f.id)
              setFavoritas((atuais) => atuais.filter((x) => x.id !== f.id))
            }}
          />

          <p className="aviso">Fonte dos valores nutricionais: {atual.fonte}</p>
        </>
      )}

      {adicionando && (
        <FolhaAdicionarAlimento
          nomeRefeicao={NOMES_REFEICAO[adicionando]}
          aoFechar={() => setAdicionando(null)}
          aoAdicionar={(alimento, gramas) => acao(registrarAlimento(data, adicionando, alimento.id, gramas))}
        />
      )}
    </main>
  )
}

function ResumoDia({ diario }: { diario: Diario }) {
  const { totais, metas } = diario
  const macros = [
    { nome: 'Proteína', valor: totais.proteinaG, meta: metas?.proteinaG, classe: 'proteina' },
    { nome: 'Carboidrato', valor: totais.carboidratoG, meta: metas?.carboidratoG, classe: 'carboidrato' },
    { nome: 'Gordura', valor: totais.gorduraG, meta: metas?.gorduraG, classe: 'gordura' },
  ]

  return (
    <section className="cartao cartao--destaque resumo-dia">
      <h2>Calorias do dia</h2>
      <p className="cartao__numero">
        {formatarNumero(totais.kcal, 0)}{' '}
        <span className="cartao__unidade">{metas ? `de ${formatarNumero(metas.kcal, 0)} kcal` : 'kcal'}</span>
      </p>
      {metas && (
        <>
          <Barra valor={totais.kcal} meta={metas.kcal} classe="destaque" rotulo="Calorias do dia" />
          <p className="cartao__legenda">
            {totais.kcal <= metas.kcal
              ? `Faltam ${formatarNumero(metas.kcal - totais.kcal, 0)} kcal para a meta`
              : `${formatarNumero(totais.kcal - metas.kcal, 0)} kcal acima da meta`}
          </p>
        </>
      )}
      <ul className="macros-dia">
        {macros.map((m) => (
          <li key={m.classe}>
            <span className="macros-dia__nome">{m.nome}</span>
            <span className="macros-dia__valor">
              {formatarNumero(m.valor, 0)}
              {m.meta != null && ` / ${m.meta}`} g
            </span>
            {m.meta != null && <Barra valor={m.valor} meta={m.meta} classe={m.classe} rotulo={m.nome} />}
          </li>
        ))}
      </ul>
      {!metas && <p className="cartao__legenda">Preencha o perfil para ver as metas do seu plano.</p>}
    </section>
  )
}

function Barra({ valor, meta, classe, rotulo }: { valor: number; meta: number; classe: string; rotulo: string }) {
  return (
    <div className="progresso" role="progressbar" aria-label={rotulo} aria-valuemin={0} aria-valuemax={meta} aria-valuenow={Math.round(valor)}>
      <span className={`progresso__barra progresso__barra--${classe}`} style={{ transform: `scaleX(${Math.min(1, meta > 0 ? valor / meta : 0)})` }} />
    </div>
  )
}

type SecaoProps = {
  refeicao: RefeicaoDiario
  data: string
  aoAdicionar: () => void
  aoAtualizar: (item: ItemDiario, gramas: number) => Promise<void>
  aoApagar: (item: ItemDiario) => Promise<void>
  aoFavoritar: (nome: string) => Promise<void>
}

function SecaoRefeicao({ refeicao, aoAdicionar, aoAtualizar, aoApagar, aoFavoritar }: SecaoProps) {
  const [editando, setEditando] = useState<number | null>(null)
  const [favoritando, setFavoritando] = useState(false)

  return (
    <section className="cartao refeicao">
      <header className="refeicao__topo">
        <h2>{refeicao.nome}</h2>
        <span className="refeicao__kcal">{formatarNumero(refeicao.totais.kcal, 0)} kcal</span>
      </header>

      {refeicao.itens.length > 0 && (
        <ul className="refeicao__itens">
          {refeicao.itens.map((item) =>
            editando === item.id ? (
              <li key={item.id}>
                <EditarItem
                  item={item}
                  aoSalvar={async (gramas) => {
                    await aoAtualizar(item, gramas)
                    setEditando(null)
                  }}
                  aoApagar={async () => {
                    await aoApagar(item)
                    setEditando(null)
                  }}
                  aoCancelar={() => setEditando(null)}
                />
              </li>
            ) : (
              <li key={item.id}>
                <button type="button" className="refeicao__item" onClick={() => setEditando(item.id)}>
                  <span className="refeicao__nome">{item.alimento.nome}</span>
                  <span className="detalhe">
                    {formatarNumero(item.gramas)} g · {formatarNumero(item.nutrientes.kcal, 0)} kcal
                  </span>
                </button>
              </li>
            ),
          )}
        </ul>
      )}

      <div className="refeicao__acoes">
        <button type="button" className="botao botao--secundario" onClick={aoAdicionar}>
          + Adicionar alimento
        </button>
        {refeicao.itens.length > 0 && !favoritando && (
          <button type="button" className="link link--pequeno" onClick={() => setFavoritando(true)}>
            Salvar como favorita
          </button>
        )}
      </div>

      {favoritando && (
        <NomeFavorita
          sugestao={`${refeicao.nome} de sempre`}
          aoSalvar={async (nome) => {
            await aoFavoritar(nome)
            setFavoritando(false)
          }}
          aoCancelar={() => setFavoritando(false)}
        />
      )}
    </section>
  )
}

function EditarItem({
  item,
  aoSalvar,
  aoApagar,
  aoCancelar,
}: {
  item: ItemDiario
  aoSalvar: (gramas: number) => Promise<void>
  aoApagar: () => Promise<void>
  aoCancelar: () => void
}) {
  const [gramas, setGramas] = useState(formatarNumero(item.gramas))
  const [erro, setErro] = useState<string | null>(null)

  async function salvar(evento: FormEvent) {
    evento.preventDefault()
    const g = lerNumero(gramas)
    if (!Number.isFinite(g) || g <= 0) return setErro('Informe os gramas.')
    try {
      await aoSalvar(g)
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
    }
  }

  return (
    <form className="editar-item" onSubmit={salvar}>
      <span className="refeicao__nome">{item.alimento.nome}</span>
      <div className="editar-item__linha">
        <label className="campo">
          <span className="campo__rotulo">Gramas</span>
          <input inputMode="decimal" value={gramas} onChange={(e) => setGramas(e.target.value)} autoFocus />
        </label>
        <button type="submit" className="botao">
          Salvar
        </button>
        <button type="button" className="botao botao--perigo" onClick={() => void aoApagar().catch((e: unknown) => setErro(String(e)))}>
          Remover
        </button>
      </div>
      {erro && <p className="erro">{erro}</p>}
      <button type="button" className="link link--pequeno" onClick={aoCancelar}>
        Cancelar
      </button>
    </form>
  )
}

function NomeFavorita({ sugestao, aoSalvar, aoCancelar }: { sugestao: string; aoSalvar: (n: string) => Promise<void>; aoCancelar: () => void }) {
  const [nome, setNome] = useState(sugestao)
  const [erro, setErro] = useState<string | null>(null)

  async function salvar(evento: FormEvent) {
    evento.preventDefault()
    try {
      await aoSalvar(nome)
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
    }
  }

  return (
    <form className="editar-item" onSubmit={salvar}>
      <div className="editar-item__linha">
        <label className="campo">
          <span className="campo__rotulo">Nome da favorita</span>
          <input value={nome} onChange={(e) => setNome(e.target.value)} maxLength={60} autoFocus />
        </label>
        <button type="submit" className="botao">
          Salvar
        </button>
      </div>
      {erro && <p className="erro">{erro}</p>}
      <button type="button" className="link link--pequeno" onClick={aoCancelar}>
        Cancelar
      </button>
    </form>
  )
}

function Favoritas({
  favoritas,
  aoUsar,
  aoApagar,
}: {
  favoritas: Favorita[]
  aoUsar: (f: Favorita, refeicao: Refeicao) => Promise<void>
  aoApagar: (f: Favorita) => Promise<void>
}) {
  const [refeicao, setRefeicao] = useState<Refeicao>(refeicaoDaHora)
  const [usada, setUsada] = useState<number | null>(null)

  return (
    <section className="secao">
      <h2>Refeições favoritas</h2>
      {favoritas.length === 0 ? (
        <p className="detalhe">
          Monte uma refeição que você repete (o “almoço de sempre”) e toque em “Salvar como favorita”. Depois é só
          registrar com um toque.
        </p>
      ) : (
        <>
          <label className="campo">
            <span className="campo__rotulo">Registrar em</span>
            <select value={refeicao} onChange={(e) => setRefeicao(e.target.value as Refeicao)}>
              {(Object.keys(NOMES_REFEICAO) as Refeicao[]).map((r) => (
                <option key={r} value={r}>
                  {NOMES_REFEICAO[r]}
                </option>
              ))}
            </select>
          </label>
          <ul className="favoritas">
            {favoritas.map((f) => (
              <li key={f.id} className="cartao favorita">
                <div>
                  <p className="favorita__nome">{f.nome}</p>
                  <p className="detalhe">
                    {formatarNumero(f.totais.kcal, 0)} kcal · {f.itens.map((i) => i.alimento.nome.split(',')[0]).join(', ')}
                  </p>
                </div>
                <div className="favorita__acoes">
                  <button
                    type="button"
                    className="botao"
                    onClick={() =>
                      void aoUsar(f, refeicao).then(
                        () => setUsada(f.id),
                        () => {},
                      )
                    }
                  >
                    {usada === f.id ? 'Registrada' : 'Registrar'}
                  </button>
                  <button
                    type="button"
                    className="link link--pequeno"
                    onClick={() => {
                      if (window.confirm(`Apagar a favorita "${f.nome}"?`)) void aoApagar(f)
                    }}
                  >
                    Apagar
                  </button>
                </div>
              </li>
            ))}
          </ul>
        </>
      )}
    </section>
  )
}
