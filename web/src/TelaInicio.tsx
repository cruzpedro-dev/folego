import { useEffect, useState } from 'react'
import {
  buscarCheckins,
  buscarDicas,
  buscarPlano,
  buscarTreino,
  type Checkins,
  type Dica,
  type Perfil,
  type PlanoTreino,
  type ResultadoPlano,
  type Usuario,
} from './api'
import { CartaoHabitos } from './CartaoHabitos'
import { navegar } from './rotas'

const OBJETIVO_TEXTO: Record<Perfil['objetivo'], string> = {
  Emagrecer: 'emagrecer',
  Manter: 'manter o peso',
  GanharMassa: 'ganhar massa',
  Saude: 'mais saúde',
}

const formatar = (n: number) => n.toLocaleString('pt-BR')

type Props = { usuario: Usuario; perfil: Perfil }

/** Tela inicial: o plano do dia calculado a partir do perfil e o resumo do treino. */
export function TelaInicio({ usuario, perfil }: Props) {
  // O plano é recalculado sempre que o perfil muda (a chave é a data de atualização).
  const [resultado, setResultado] = useState<{ chave: string; dados?: ResultadoPlano; erro?: string } | null>(null)

  useEffect(() => {
    let ativo = true
    buscarPlano().then(
      (dados) => ativo && setResultado({ chave: perfil.atualizadoEm, dados }),
      (e: unknown) => ativo && setResultado({ chave: perfil.atualizadoEm, erro: e instanceof Error ? e.message : String(e) }),
    )
    return () => {
      ativo = false
    }
  }, [perfil.atualizadoEm])

  const atual = resultado?.chave === perfil.atualizadoEm ? resultado : null

  return (
    <main className="pagina">
      <header className="pagina__topo pagina__topo--linha">
        <div>
          <h1>Olá, {usuario.nome.split(' ')[0]}!</h1>
          <p className="lema">
            Objetivo: {OBJETIVO_TEXTO[perfil.objetivo]} · {perfil.idade} anos · {formatar(perfil.pesoKg)} kg
          </p>
        </div>
        <img src={`${import.meta.env.BASE_URL}logo.svg`} alt="" className="logo" width={48} height={48} />
      </header>

      {!atual && <p className="lema">Calculando seu plano…</p>}
      {atual?.erro && (
        <p className="erro" role="alert">
          {atual.erro}
        </p>
      )}
      <CartaoDicas />

      <CartaoCheckin />

      <CartaoHabitos />

      {atual?.dados && <Plano resultado={atual.dados} />}

      <ResumoTreino />

      <button type="button" className="link" onClick={() => navegar('/perfil')}>
        Editar perfil
      </button>

      <p className="aviso">
        Os números são estimativas para adultos saudáveis, feitas com fórmulas conhecidas. Não substituem médico,
        nutricionista nem educador físico.
      </p>
    </main>
  )
}

function Plano({ resultado }: { resultado: ResultadoPlano }) {
  const { plano, bloqueio, imc, categoriaImc } = resultado

  const cartaoImc = (
    <section className="cartao">
      <h2>IMC</h2>
      <p className="cartao__numero">{formatar(imc)}</p>
      <p className="cartao__legenda">{categoriaImc}</p>
    </section>
  )

  if (!plano) {
    return (
      <div className="cartoes">
        <section className="cartao cartao--alerta" role="alert">
          <h2>Seu plano precisa de um profissional</h2>
          <p>{bloqueio}</p>
        </section>
        {cartaoImc}
      </div>
    )
  }

  const { proteinaG, carboidratoG, gorduraG } = plano.macros
  const macros = [
    { nome: 'Proteína', g: proteinaG, kcal: proteinaG * 4, classe: 'proteina' },
    { nome: 'Carboidrato', g: carboidratoG, kcal: carboidratoG * 4, classe: 'carboidrato' },
    { nome: 'Gordura', g: gorduraG, kcal: gorduraG * 9, classe: 'gordura' },
  ]
  const totalKcal = macros.reduce((soma, m) => soma + m.kcal, 0)

  return (
    <div className="cartoes">
      <section className="cartao cartao--destaque">
        <h2>Meta do dia</h2>
        <p className="cartao__numero">
          {formatar(plano.metaKcal)} <span className="cartao__unidade">kcal</span>
        </p>
        <p className="cartao__legenda">
          Gasto estimado: {formatar(plano.gastoDiarioKcal)} kcal por dia ({formatar(plano.tmbKcal)} em repouso)
        </p>
      </section>

      <section className="cartao cartao--largo">
        <h2>Proteína, carboidrato e gordura</h2>
        <div className="barra" role="img" aria-label="Divisão das calorias entre proteína, carboidrato e gordura">
          {macros.map((m) => (
            <span key={m.classe} className={`barra__parte barra__parte--${m.classe}`} style={{ flexGrow: m.kcal }} />
          ))}
        </div>
        <ul className="macros">
          {macros.map((m) => (
            <li key={m.classe}>
              <span className={`ponto ponto--${m.classe}`} aria-hidden="true" />
              <strong>{m.nome}</strong>
              <span>{formatar(m.g)} g</span>
              <span className="macros__pct">{Math.round((m.kcal / totalKcal) * 100)}%</span>
            </li>
          ))}
        </ul>
      </section>

      <section className="cartao">
        <h2>Água</h2>
        <p className="cartao__numero">
          {formatar(plano.aguaMl / 1000)} <span className="cartao__unidade">litros</span>
        </p>
        <p className="cartao__legenda">por dia</p>
      </section>

      {cartaoImc}

      {plano.avisos.length > 0 && (
        <section className="cartao cartao--largo cartao--info">
          {plano.avisos.map((a) => (
            <p key={a}>{a}</p>
          ))}
        </section>
      )}
    </div>
  )
}

/** Cartão do treino na tela inicial: semana e próximo treino. */
function ResumoTreino() {
  // undefined = carregando; null = ainda não montou o treino.
  const [plano, setPlano] = useState<PlanoTreino | null | undefined>(undefined)

  useEffect(() => {
    let ativo = true
    buscarTreino().then(
      (p) => ativo && setPlano(p),
      () => ativo && setPlano(null),
    )
    return () => {
      ativo = false
    }
  }, [])

  if (plano === undefined) return null

  if (plano === null) {
    return (
      <section className="cartao">
        <h2>Treino</h2>
        <p>Monte uma divisão de treino pelos dias que você vai à academia.</p>
        <button type="button" className="botao botao--secundario" onClick={() => navegar('/treino')}>
          Montar meu treino
        </button>
      </section>
    )
  }

  const proxima = plano.fichas.find((f) => f.id === plano.proximaFichaId)
  const { treinosFeitos, meta } = plano.semana

  return (
    <section className="cartao">
      <h2>Treino da semana</h2>
      <p className="cartao__numero">
        {treinosFeitos} <span className="cartao__unidade">de {meta}</span>
      </p>
      <p className="cartao__legenda">
        {plano.sessaoEmAndamentoId
          ? 'Você tem um treino em andamento.'
          : proxima && `Próximo: treino ${proxima.letra} (${proxima.nome.split(':')[0].toLowerCase()})`}
      </p>
      <button type="button" className="botao botao--secundario" onClick={() => navegar('/treino')}>
        {plano.sessaoEmAndamentoId ? 'Continuar treino' : 'Ir para o treino'}
      </button>
    </section>
  )
}
/** Lembrete do check-in semanal (só aparece quando está na hora) e atalho para o calendário. */
function CartaoCheckin() {
  const [dados, setDados] = useState<Checkins | null>(null)

  useEffect(() => {
    let ativo = true
    buscarCheckins().then(
      (d) => ativo && setDados(d),
      () => {},
    )
    return () => {
      ativo = false
    }
  }, [])

  if (!dados) return null

  return (
    <section className={`cartao${dados.checkinPendente ? ' cartao--destaque' : ''}`}>
      <h2>Check-in semanal</h2>
      {dados.checkinPendente ? (
        <p>{dados.checkins.length === 0 ? 'Faça o primeiro check-in para acompanhar o seu peso.' : 'Está na hora do check-in da semana.'}</p>
      ) : (
        <p className="cartao__legenda">{dados.analise.mensagem}</p>
      )}
      <div className="acoes-linha">
        <button type="button" className={`botao${dados.checkinPendente ? '' : ' botao--secundario'}`} onClick={() => navegar('/checkin')}>
          {dados.checkinPendente ? 'Fazer check-in' : 'Ver check-ins'}
        </button>
        <button type="button" className="botao botao--secundario" onClick={() => navegar('/calendario')}>
          Calendário
        </button>
        <button type="button" className="botao botao--secundario" onClick={() => navegar('/economia')}>
          Economia
        </button>
      </div>
    </section>
  )
}
/** Três dicas do dia (por regras) e o atalho para o resumo da semana. */
function CartaoDicas() {
  const [dicas, setDicas] = useState<Dica[] | null>(null)

  useEffect(() => {
    let ativo = true
    buscarDicas().then(
      (d) => ativo && setDicas(d.dicas),
      () => {},
    )
    return () => {
      ativo = false
    }
  }, [])

  if (!dicas) return null

  return (
    <section className="cartao dicas" aria-labelledby="titulo-dicas">
      <h2 id="titulo-dicas">Dicas de hoje</h2>
      <ul className="dicas__lista">
        {dicas.map((d) => (
          <li key={d.codigo}>
            <strong>{d.titulo}</strong>
            <span>{d.texto}</span>
          </li>
        ))}
      </ul>
      <button type="button" className="link link--pequeno" onClick={() => navegar('/resumo')}>
        Ver o resumo da semana
      </button>
    </section>
  )
}