import { useEffect, useRef, useState, type FormEvent } from 'react'
import { pesquisarAlimentos, type AlimentoResumo } from './api'
import { aRefeicao, formatarNumero, lerNumero } from './formato'

const PORCOES = [50, 100, 150, 200]

type Props = {
  nomeRefeicao: string
  aoAdicionar: (alimento: AlimentoResumo, gramas: number) => Promise<void>
  aoFechar: () => void
}

/** Busca na TACO e escolhe a quantidade em gramas, com as calorias calculadas na hora. */
export function FolhaAdicionarAlimento({ nomeRefeicao, aoAdicionar, aoFechar }: Props) {
  const [busca, setBusca] = useState('')
  const [resultado, setResultado] = useState<{ busca: string; itens: AlimentoResumo[] } | null>(null)
  const [escolhido, setEscolhido] = useState<AlimentoResumo | null>(null)
  const campoBusca = useRef<HTMLInputElement>(null)

  useEffect(() => {
    campoBusca.current?.focus()
    const aoTeclar = (e: KeyboardEvent) => e.key === 'Escape' && aoFechar()
    window.addEventListener('keydown', aoTeclar)
    return () => window.removeEventListener('keydown', aoTeclar)
  }, [aoFechar])

  // Busca com uma pequena espera, para não chamar a API a cada letra.
  useEffect(() => {
    const termo = busca.trim()
    if (termo.length < 2) return
    const controle = new AbortController()
    const espera = window.setTimeout(() => {
      pesquisarAlimentos(termo, controle.signal).then(
        (itens) => setResultado({ busca: termo, itens }),
        () => {},
      )
    }, 250)
    return () => {
      window.clearTimeout(espera)
      controle.abort()
    }
  }, [busca])

  const termo = busca.trim()
  const itens = termo.length >= 2 && resultado?.busca === termo ? resultado.itens : null

  return (
    <div className="folha__fundo" onClick={aoFechar}>
      <section className="folha" role="dialog" aria-modal="true" aria-labelledby="titulo-adicionar" onClick={(e) => e.stopPropagation()}>
        <header className="folha__topo">
          <div>
            <h2 id="titulo-adicionar">Adicionar {aRefeicao(nomeRefeicao)}</h2>
            <p className="detalhe">Valores da Tabela TACO (Unicamp)</p>
          </div>
          <button type="button" className="botao-icone" onClick={aoFechar} aria-label="Fechar">
            ×
          </button>
        </header>

        {escolhido ? (
          <EscolherQuantidade
            alimento={escolhido}
            aoVoltar={() => setEscolhido(null)}
            aoConfirmar={async (gramas) => {
              await aoAdicionar(escolhido, gramas)
              setEscolhido(null)
              setBusca('')
              campoBusca.current?.focus()
            }}
          />
        ) : (
          <>
            <label className="campo">
              <span className="campo__rotulo">Buscar alimento</span>
              <input
                ref={campoBusca}
                type="search"
                value={busca}
                onChange={(e) => setBusca(e.target.value)}
                placeholder="Ex.: arroz cozido, banana, frango"
                autoComplete="off"
              />
            </label>

            {termo.length >= 2 && !itens && <p className="detalhe">Buscando…</p>}
            {itens?.length === 0 && <p className="detalhe">Nada encontrado. Tente outra palavra (ex.: “feijão” em vez de “feijoada”).</p>}
            {itens && itens.length > 0 && (
              <ul className="lista-botoes">
                {itens.map((a) => (
                  <li key={a.id}>
                    <button type="button" onClick={() => setEscolhido(a)}>
                      <span>{a.nome}</span>
                      <span className="detalhe">{formatarNumero(a.kcal, 0)} kcal/100 g</span>
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </>
        )}
      </section>
    </div>
  )
}

function EscolherQuantidade({
  alimento,
  aoVoltar,
  aoConfirmar,
}: {
  alimento: AlimentoResumo
  aoVoltar: () => void
  aoConfirmar: (gramas: number) => Promise<void>
}) {
  const [gramas, setGramas] = useState('100')
  const [enviando, setEnviando] = useState(false)
  const [erro, setErro] = useState<string | null>(null)

  const g = lerNumero(gramas)
  const valido = Number.isFinite(g) && g > 0 && g <= 5000
  const f = valido ? g / 100 : 0

  async function enviar(evento: FormEvent) {
    evento.preventDefault()
    if (!valido) return
    setEnviando(true)
    setErro(null)
    try {
      await aoConfirmar(g)
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
    } finally {
      setEnviando(false)
    }
  }

  return (
    <form className="quantidade" onSubmit={enviar}>
      <p className="cartao__titulo">{alimento.nome}</p>
      <p className="detalhe">{alimento.grupo}</p>

      <label className="campo">
        <span className="campo__rotulo">Quantidade (gramas)</span>
        <input inputMode="decimal" value={gramas} onChange={(e) => setGramas(e.target.value)} autoFocus />
      </label>
      <div className="fichas-rapidas">
        {PORCOES.map((p) => (
          <button key={p} type="button" className={`ficha-rapida${g === p ? ' ficha-rapida--ativa' : ''}`} onClick={() => setGramas(String(p))}>
            {p} g
          </button>
        ))}
      </div>

      <dl className="previa">
        <div>
          <dt>Energia</dt>
          <dd>{formatarNumero(alimento.kcal * f, 0)} kcal</dd>
        </div>
        <div>
          <dt>Proteína</dt>
          <dd>{formatarNumero(alimento.proteinaG * f)} g</dd>
        </div>
        <div>
          <dt>Carboidrato</dt>
          <dd>{formatarNumero(alimento.carboidratoG * f)} g</dd>
        </div>
        <div>
          <dt>Gordura</dt>
          <dd>{formatarNumero(alimento.gorduraG * f)} g</dd>
        </div>
      </dl>

      {erro && <p className="erro">{erro}</p>}
      <button type="submit" className="botao" disabled={!valido || enviando}>
        {enviando ? 'Adicionando…' : 'Adicionar'}
      </button>
      <button type="button" className="link" onClick={aoVoltar}>
        Escolher outro alimento
      </button>
    </form>
  )
}
