import { useState } from 'react'
import { buscarCardapio, type Cardapio, type Refeicao } from './api'
import { formatarNumero, naRefeicao } from './formato'

type Props = { data: string; aoUsar: (refeicao: Refeicao) => Promise<void> }

/** Cardápio sugerido do dia (só carrega quando a pessoa abre). */
export function SugestaoCardapio({ data, aoUsar }: Props) {
  const [cardapio, setCardapio] = useState<{ data: string; valor?: Cardapio; erro?: string } | null>(null)
  const [usadas, setUsadas] = useState<Refeicao[]>([])

  function aoAbrir(aberto: boolean) {
    if (!aberto || cardapio?.data === data) return
    setUsadas([])
    buscarCardapio(data).then(
      (valor) => setCardapio({ data, valor }),
      (e: unknown) => setCardapio({ data, erro: e instanceof Error ? e.message : String(e) }),
    )
  }

  const atual = cardapio?.data === data ? cardapio : null

  return (
    <details className="ficha cardapio" onToggle={(e) => aoAbrir(e.currentTarget.open)}>
      <summary>
        <span className="ficha__nome">Sugestão de cardápio para o dia</span>
      </summary>

      {!atual && <p className="detalhe">Montando…</p>}
      {atual?.erro && <p className="detalhe">{atual.erro}</p>}
      {atual?.valor && (
        <>
          <p className="detalhe">
            {formatarNumero(atual.valor.totais.kcal, 0)} kcal no total (meta: {formatarNumero(atual.valor.metaKcal, 0)} kcal).{' '}
            {atual.valor.aviso}
          </p>
          {atual.valor.refeicoes.map((r) => (
            <div key={r.refeicao} className="cardapio__refeicao">
              <div className="refeicao__topo">
                <strong>{r.nome}</strong>
                <span className="refeicao__kcal">{formatarNumero(r.totais.kcal, 0)} kcal</span>
              </div>
              <ul className="cardapio__itens">
                {r.itens.map((i) => (
                  <li key={i.alimento.id}>
                    {i.alimento.nome} <span className="detalhe">· {formatarNumero(i.gramas)} g</span>
                  </li>
                ))}
              </ul>
              <button
                type="button"
                className="link link--pequeno"
                disabled={usadas.includes(r.refeicao)}
                onClick={() =>
                  void aoUsar(r.refeicao).then(
                    () => setUsadas((u) => [...u, r.refeicao]),
                    () => {},
                  )
                }
              >
                {usadas.includes(r.refeicao) ? 'Registrado no diário' : `Registrar ${naRefeicao(r.nome)}`}
              </button>
            </div>
          ))}
        </>
      )}
    </details>
  )
}
