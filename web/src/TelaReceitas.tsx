import { useEffect, useState } from 'react'
import {
  buscarReceita,
  listarReceitas,
  registrarReceita,
  type CategoriaReceita,
  type ReceitaDetalhe,
  type ReceitaResumo,
  type Refeicao,
} from './api'
import { formatarNumero, lerNumero, naRefeicao } from './formato'
import { navegar } from './rotas'

const CATEGORIAS: { valor: CategoriaReceita | null; nome: string }[] = [
  { valor: null, nome: 'Todas' },
  { valor: 'CafeDaManha', nome: 'Café da manhã' },
  { valor: 'PratoPrincipal', nome: 'Prato principal' },
  { valor: 'Lanche', nome: 'Lanche' },
  { valor: 'Doce', nome: 'Doce' },
]

const REFEICOES: { valor: Refeicao; nome: string }[] = [
  { valor: 'CafeDaManha', nome: 'Café da manhã' },
  { valor: 'Almoco', nome: 'Almoço' },
  { valor: 'Lanche', nome: 'Lanche' },
  { valor: 'Jantar', nome: 'Jantar' },
  { valor: 'Ceia', nome: 'Ceia' },
]

/** Lista de receitas fit, filtradas pelas suas restrições. */
export function TelaReceitas() {
  const [categoria, setCategoria] = useState<CategoriaReceita | null>(null)
  const [todas, setTodas] = useState(false)
  const [resultado, setResultado] = useState<{ chave: string; itens?: ReceitaResumo[]; erro?: string } | null>(null)
  const chave = `${categoria}-${todas}`

  useEffect(() => {
    let ativo = true
    listarReceitas(categoria, todas).then(
      (itens) => ativo && setResultado({ chave, itens }),
      (e: unknown) => ativo && setResultado({ chave, erro: e instanceof Error ? e.message : String(e) }),
    )
    return () => {
      ativo = false
    }
  }, [categoria, todas, chave])

  const atual = resultado?.chave === chave ? resultado : null

  return (
    <main className="pagina">
      <header className="pagina__topo">
        <button type="button" className="link link--voltar" onClick={() => navegar('/alimentacao')}>
          ← Alimentação
        </button>
        <h1>Receitas fit</h1>
        <p className="lema">Receitas simples, com os valores calculados pela Tabela TACO. Já filtradas pelas suas restrições.</p>
      </header>

      <div className="fichas-rapidas" role="group" aria-label="Categoria">
        {CATEGORIAS.map((c) => (
          <button
            key={c.nome}
            type="button"
            className={`ficha-rapida${categoria === c.valor ? ' ficha-rapida--ativa' : ''}`}
            aria-pressed={categoria === c.valor}
            onClick={() => setCategoria(c.valor)}
          >
            {c.nome}
          </button>
        ))}
      </div>

      {!atual && <p className="lema">Carregando…</p>}
      {atual?.erro && <p className="erro">{atual.erro}</p>}
      {atual?.itens && (
        <ul className="lista-receitas">
          {atual.itens.map((r) => (
            <li key={r.slug}>
              <button type="button" className={`cartao receita${r.serveParaVoce ? '' : ' receita--fora'}`} onClick={() => navegar(`/receitas/${r.slug}`)}>
                <span className="receita__nome">{r.nome}</span>
                <span className="detalhe">
                  {r.categoriaNome} · {r.tempoMinutos} min · {formatarNumero(r.porPorcao.kcal, 0)} kcal ·{' '}
                  {formatarNumero(r.porPorcao.proteinaG, 0)} g de proteína
                </span>
                {!r.serveParaVoce && <span className="detalhe">Não combina com suas restrições</span>}
              </button>
            </li>
          ))}
          {atual.itens.length === 0 && <p className="detalhe">Nenhuma receita nessa categoria para as suas restrições.</p>}
        </ul>
      )}

      <label className="opcao opcao--caixa">
        <input type="checkbox" checked={todas} onChange={(e) => setTodas(e.target.checked)} />
        Mostrar também as que não combinam com minhas restrições
      </label>
    </main>
  )
}

/** Uma receita: ingredientes, preparo, valores por porção e registrar no diário. */
export function TelaReceita({ slug }: { slug: string }) {
  const [receita, setReceita] = useState<ReceitaDetalhe | null>(null)
  const [erro, setErro] = useState<string | null>(null)
  const [refeicao, setRefeicao] = useState<Refeicao>('Lanche')
  const [porcoes, setPorcoes] = useState('1')
  const [estado, setEstado] = useState<'parado' | 'enviando' | 'feito'>('parado')

  useEffect(() => {
    buscarReceita(slug).then(
      (r) => {
        setReceita(r)
        setRefeicao(r.categoria === 'CafeDaManha' ? 'CafeDaManha' : r.categoria === 'PratoPrincipal' ? 'Almoco' : 'Lanche')
      },
      (e: unknown) => setErro(e instanceof Error ? e.message : String(e)),
    )
  }, [slug])

  if (!receita) {
    return (
      <main className="pagina">
        {erro ? <p className="erro">{erro}</p> : <p className="lema">Carregando…</p>}
      </main>
    )
  }

  const n = receita.porPorcao
  const nomeRefeicao = REFEICOES.find((r) => r.valor === refeicao)!.nome

  async function registrar() {
    const p = lerNumero(porcoes)
    if (!Number.isFinite(p) || p <= 0) return setErro('Informe as porções.')
    setErro(null)
    setEstado('enviando')
    try {
      await registrarReceita(slug, refeicao, p)
      setEstado('feito')
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
      setEstado('parado')
    }
  }

  return (
    <main className="pagina">
      <header className="pagina__topo">
        <button type="button" className="link link--voltar" onClick={() => navegar('/receitas')}>
          ← Receitas
        </button>
        <h1>{receita.nome}</h1>
        <p className="lema">
          {receita.categoriaNome} · {receita.tempoMinutos} min · rende {receita.porcoes} {receita.porcoes === 1 ? 'porção' : 'porções'}
        </p>
        {!receita.serveParaVoce && <p className="erro">Atenção: tem ingrediente que não combina com as suas restrições.</p>}
      </header>

      <dl className="previa">
        <div>
          <dt>Energia</dt>
          <dd>{formatarNumero(n.kcal, 0)} kcal</dd>
        </div>
        <div>
          <dt>Proteína</dt>
          <dd>{formatarNumero(n.proteinaG)} g</dd>
        </div>
        <div>
          <dt>Carboidrato</dt>
          <dd>{formatarNumero(n.carboidratoG)} g</dd>
        </div>
        <div>
          <dt>Gordura</dt>
          <dd>{formatarNumero(n.gorduraG)} g</dd>
        </div>
      </dl>
      <p className="detalhe">Valores por porção.</p>

      <section className="cartao">
        <h2>Ingredientes</h2>
        <ul className="ingredientes">
          {receita.ingredientes.map((i) => (
            <li key={i.medida}>{i.medida}</li>
          ))}
        </ul>
      </section>

      <section className="cartao">
        <h2>Modo de preparo</h2>
        <ol className="passos">
          {receita.preparo.map((p) => (
            <li key={p}>{p}</li>
          ))}
        </ol>
        <p className="dica">{receita.dica}</p>
      </section>

      <section className="cartao">
        <h2>Comi esta receita</h2>
        <div className="linha">
          <label className="campo">
            <span className="campo__rotulo">Refeição</span>
            <select
              value={refeicao}
              onChange={(e) => {
                setRefeicao(e.target.value as Refeicao)
                setEstado('parado')
              }}
            >
              {REFEICOES.map((r) => (
                <option key={r.valor} value={r.valor}>
                  {r.nome}
                </option>
              ))}
            </select>
          </label>
          <label className="campo">
            <span className="campo__rotulo">Porções</span>
            <input
              inputMode="decimal"
              value={porcoes}
              onChange={(e) => {
                setPorcoes(e.target.value)
                setEstado('parado')
              }}
            />
          </label>
        </div>
        {erro && <p className="erro">{erro}</p>}
        <button type="button" className="botao" disabled={estado === 'enviando'} onClick={() => void registrar()}>
          {estado === 'feito' ? `Registrado ${naRefeicao(nomeRefeicao)}` : `Registrar ${naRefeicao(nomeRefeicao)} de hoje`}
        </button>
      </section>

      <p className="aviso">Valores nutricionais: {receita.fonte}</p>
    </main>
  )
}
