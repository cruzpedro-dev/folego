import { useCallback, useEffect, useState, type FormEvent } from 'react'
import {
  adicionarSuplemento,
  apagarSuplemento,
  buscarEconomia,
  salvarConfigEconomia,
  type ConfigEconomia,
  type Economia,
} from './api'
import { formatarDia, lerNumero, plural } from './formato'
import { navegar } from './rotas'

const real = (v: number) => v.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' })

function mesAtual() {
  const d = new Date()
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`
}

/** Economia do mês: custo por treino, quanto economizou cozinhando e gastos com suplementos. */
export function TelaEconomia() {
  const [mes] = useState(mesAtual)
  const [dados, setDados] = useState<Economia | null>(null)
  const [erro, setErro] = useState<string | null>(null)

  const carregar = useCallback(
    () => buscarEconomia(mes).then(setDados, (e: unknown) => setErro(e instanceof Error ? e.message : String(e))),
    [mes],
  )

  useEffect(() => {
    void carregar()
  }, [carregar])

  const nomeMes = new Date(`${mes}-01T12:00:00`).toLocaleDateString('pt-BR', { month: 'long' })

  return (
    <main className="pagina">
      <header className="pagina__topo">
        <button type="button" className="link link--voltar" onClick={() => navegar('/')}>
          ← Início
        </button>
        <h1>Economia</h1>
        <p className="lema">Contas de {nomeMes}, com os preços que você informar.</p>
      </header>

      {erro && <p className="erro">{erro}</p>}
      {!dados ? (
        <p className="lema">Carregando…</p>
      ) : (
        <>
          <div className="cartoes">
            <section className="cartao">
              <h2>Custo por treino</h2>
              <p className="cartao__numero">{dados.custoPorTreino != null ? real(dados.custoPorTreino) : '—'}</p>
              <p className="cartao__legenda">
                {dados.config.mensalidadeAcademia == null
                  ? 'Informe a mensalidade abaixo.'
                  : `${real(dados.config.mensalidadeAcademia)} ÷ ${plural(dados.treinosNoMes, 'treino', 'treinos')}`}
              </p>
            </section>
            <section className="cartao">
              <h2>Economizou cozinhando</h2>
              <p className="cartao__numero">{dados.economiaDelivery != null ? real(dados.economiaDelivery) : '—'}</p>
              <p className="cartao__legenda">
                {plural(dados.refeicoesEmCasa, 'almoço ou jantar', 'almoços e jantares')} no diário
              </p>
            </section>
            <section className="cartao cartao--largo">
              <h2>Suplementos no mês</h2>
              <p className="cartao__numero">{real(dados.totalSuplementos)}</p>
            </section>
          </div>

          <p className="detalhe">
            A economia considera que os almoços e jantares registrados no diário foram feitos em casa, no lugar de um
            delivery.
          </p>

          <FormPrecos config={dados.config} aoSalvar={async (c) => {
            await salvarConfigEconomia(c)
            await carregar()
          }} />

          <Suplementos dados={dados} aoMudar={carregar} />
        </>
      )}
    </main>
  )
}

function campoValor(v: number | null) {
  return v == null ? '' : v.toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
}

function lerValor(texto: string) {
  if (!texto.trim()) return null
  // "1.234,56" → 1234.56
  return lerNumero(texto.replace(/\./g, ''))
}

function FormPrecos({ config, aoSalvar }: { config: ConfigEconomia; aoSalvar: (c: ConfigEconomia) => Promise<void> }) {
  const [mensalidade, setMensalidade] = useState(campoValor(config.mensalidadeAcademia))
  const [delivery, setDelivery] = useState(campoValor(config.precoDelivery))
  const [casa, setCasa] = useState(campoValor(config.custoRefeicaoCasa))
  const [estado, setEstado] = useState<'parado' | 'salvando' | 'salvo'>('parado')
  const [erro, setErro] = useState<string | null>(null)

  async function salvar(evento: FormEvent) {
    evento.preventDefault()
    const valores = [lerValor(mensalidade), lerValor(delivery), lerValor(casa)]
    if (valores.some((v) => v !== null && (!Number.isFinite(v) || v < 0))) {
      setErro('Confira os valores.')
      return
    }
    setErro(null)
    setEstado('salvando')
    try {
      await aoSalvar({ mensalidadeAcademia: valores[0], precoDelivery: valores[1], custoRefeicaoCasa: valores[2] })
      setEstado('salvo')
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
      setEstado('parado')
    }
  }

  const mudar = (f: (v: string) => void) => (e: React.ChangeEvent<HTMLInputElement>) => {
    f(e.target.value)
    setEstado('parado')
  }

  return (
    <section className="cartao">
      <h2>Seus preços</h2>
      <form className="formulario formulario--largo" onSubmit={salvar}>
        <label className="campo">
          <span className="campo__rotulo">Mensalidade da academia (R$)</span>
          <input inputMode="decimal" value={mensalidade} onChange={mudar(setMensalidade)} placeholder="99,90" />
        </label>
        <div className="linha">
          <label className="campo">
            <span className="campo__rotulo">Um delivery (R$)</span>
            <input inputMode="decimal" value={delivery} onChange={mudar(setDelivery)} placeholder="40,00" />
          </label>
          <label className="campo">
            <span className="campo__rotulo">Refeição em casa (R$)</span>
            <input inputMode="decimal" value={casa} onChange={mudar(setCasa)} placeholder="15,00" />
          </label>
        </div>
        {erro && <p className="erro">{erro}</p>}
        <button type="submit" className="botao" disabled={estado === 'salvando'}>
          {estado === 'salvo' ? 'Salvo' : estado === 'salvando' ? 'Salvando…' : 'Salvar preços'}
        </button>
      </form>
    </section>
  )
}

function Suplementos({ dados, aoMudar }: { dados: Economia; aoMudar: () => Promise<void> }) {
  const [descricao, setDescricao] = useState('')
  const [valor, setValor] = useState('')
  const [erro, setErro] = useState<string | null>(null)

  async function adicionar(evento: FormEvent) {
    evento.preventDefault()
    const v = lerValor(valor)
    if (!descricao.trim() || v === null || !Number.isFinite(v) || v <= 0) {
      setErro('Informe o nome e o valor.')
      return
    }
    setErro(null)
    try {
      await adicionarSuplemento(descricao.trim(), v)
      setDescricao('')
      setValor('')
      await aoMudar()
    } catch (e) {
      setErro(e instanceof Error ? e.message : String(e))
    }
  }

  return (
    <section className="secao">
      <h2>Gastos com suplementos</h2>
      <form className="nova-serie" onSubmit={adicionar}>
        <label className="campo">
          <span className="campo__rotulo">O quê</span>
          <input value={descricao} onChange={(e) => setDescricao(e.target.value)} maxLength={80} placeholder="Whey" />
        </label>
        <label className="campo">
          <span className="campo__rotulo">Valor (R$)</span>
          <input inputMode="decimal" value={valor} onChange={(e) => setValor(e.target.value)} placeholder="129,90" />
        </label>
        <button type="submit" className="botao">
          Adicionar
        </button>
      </form>
      {erro && <p className="erro">{erro}</p>}
      {dados.suplementos.length > 0 && (
        <ul className="lista-simples historico-peso">
          {dados.suplementos.map((s) => (
            <li key={s.id}>
              <span>
                {s.descricao} <span className="detalhe">· {formatarDia(`${s.data}T12:00:00`)}</span>
              </span>
              <strong>{real(s.valor)}</strong>
              <button
                type="button"
                className="botao-icone"
                aria-label={`Apagar ${s.descricao}`}
                onClick={() => void apagarSuplemento(s.id).then(aoMudar)}
              >
                ×
              </button>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
