import { useCallback, useEffect, useState } from 'react'
import { buscarEu, buscarPerfil, sairDaConta, sincronizarNotificacoes, temSessao, type Perfil, type Usuario } from './api'
import { navegar, useRota } from './rotas'
import { TelaAcesso } from './TelaAcesso'
import { TelaAlimentacao } from './TelaAlimentacao'
import { TelaCalendario } from './TelaCalendario'
import { TelaCheckin } from './TelaCheckin'
import { TelaEconomia } from './TelaEconomia'
import { TelaReceita, TelaReceitas } from './TelaReceitas'
import { TelaResumo } from './TelaResumo'
import { TelaInicio } from './TelaInicio'
import { TelaPerfil } from './TelaPerfil'
import { TelaSessao } from './TelaSessao'
import { TelaTreino } from './TelaTreino'

type Estado =
  | { tela: 'carregando' }
  | { tela: 'acesso' }
  | { tela: 'app'; usuario: Usuario; perfil: Perfil | null }

function App() {
  const [estado, setEstado] = useState<Estado>(() => (temSessao() ? { tela: 'carregando' } : { tela: 'acesso' }))

  // Depois de entrar: busca a pessoa e o perfil.
  const carregar = useCallback(
    () =>
      Promise.all([buscarEu(), buscarPerfil()]).then(
        ([usuario, perfil]) => {
          setEstado({ tela: 'app', usuario, perfil })
          // Se este aparelho já recebe notificações, reenvia a inscrição (o navegador pode tê-la trocado).
          sincronizarNotificacoes().catch(() => {})
        },
        () => setEstado({ tela: 'acesso' }),
      ),
    [],
  )

  // Abriu o app com sessão salva: confere o token e carrega os dados.
  useEffect(() => {
    if (temSessao()) void carregar()
  }, [carregar])

  if (estado.tela === 'carregando') {
    return (
      <main className="inicio">
        <p className="lema">Carregando…</p>
      </main>
    )
  }

  if (estado.tela === 'acesso') {
    return <TelaAcesso aoEntrar={() => void carregar()} />
  }

  const { usuario, perfil } = estado

  // Sem perfil ainda: primeiro passo obrigatório.
  if (!perfil) {
    return <TelaPerfil perfil={null} aoSalvar={(salvo) => setEstado({ tela: 'app', usuario, perfil: salvo })} />
  }

  return (
    <Logado
      usuario={usuario}
      perfil={perfil}
      aoMudarPerfil={(salvo) => setEstado({ tela: 'app', usuario, perfil: salvo })}
      aoSair={() => {
        void sairDaConta().then(() => {
          navegar('/')
          setEstado({ tela: 'acesso' })
        })
      }}
    />
  )
}

type LogadoProps = { usuario: Usuario; perfil: Perfil; aoMudarPerfil: (p: Perfil) => void; aoSair: () => void }

function Logado({ usuario, perfil, aoMudarPerfil, aoSair }: LogadoProps) {
  const rota = useRota()
  const sessao = /^\/treino\/sessao\/(\d+)$/.exec(rota)

  const receita = /^\/receitas\/([a-z0-9-]+)$/.exec(rota)

  let tela
  if (receita) {
    tela = <TelaReceita key={receita[1]} slug={receita[1]} />
  } else if (rota === '/receitas') {
    tela = <TelaReceitas />
  } else if (rota === '/resumo') {
    tela = <TelaResumo />
  } else if (sessao) {
    tela = <TelaSessao key={sessao[1]} id={Number(sessao[1])} />
  } else if (rota === '/economia') {
    tela = <TelaEconomia />
  } else if (rota === '/calendario') {
    tela = <TelaCalendario />
  } else if (rota === '/checkin') {
    tela = <TelaCheckin aoMudarPeso={() => void buscarPerfil().then((p) => p && aoMudarPerfil(p))} />
  } else if (rota === '/alimentacao') {
    tela = <TelaAlimentacao />
  } else if (rota === '/treino') {
    tela = <TelaTreino perfil={perfil} />
  } else if (rota === '/perfil') {
    tela = (
      <TelaPerfil
        perfil={perfil}
        aoSalvar={(salvo) => {
          aoMudarPerfil(salvo)
          navegar('/')
        }}
        aoCancelar={() => navegar('/')}
        aoSair={aoSair}
      />
    )
  } else {
    tela = <TelaInicio usuario={usuario} perfil={perfil} />
  }

  return (
    <>
      {tela}
      {!sessao && <BarraAbas rota={rota} />}
    </>
  )
}

const ABAS = [
  { rota: '/', nome: 'Início', icone: 'M3 10.5 12 3l9 7.5V21h-6v-6H9v6H3z' },
  {
    rota: '/alimentacao',
    nome: 'Alimentação',
    icone: 'M7 2v8a3 3 0 0 0 2 2.83V22h2v-9.17A3 3 0 0 0 13 10V2h-1.5v6h-1V2h-1v6h-1V2zm10 0c-1.9 0-3 2.4-3 5.5V14h2v8h2V2z',
  },
  { rota: '/treino', nome: 'Treino', icone: 'M2 10h3V7h2v10H5v-3H2zm20 0h-3V7h-2v10h2v-3h3zM8 11h8v2H8z' },
  { rota: '/perfil', nome: 'Perfil', icone: 'M12 12a4.5 4.5 0 1 0 0-9 4.5 4.5 0 0 0 0 9zm-8 9a8 8 0 0 1 16 0z' },
]

function BarraAbas({ rota }: { rota: string }) {
  return (
    <nav className="abas" aria-label="Seções do app">
      {ABAS.map((aba) => {
        const ativa =
          aba.rota === '/'
            ? rota === '/'
            : rota.startsWith(aba.rota) || (aba.rota === '/alimentacao' && rota.startsWith('/receitas'))
        return (
          <a key={aba.rota} href={`#${aba.rota}`} className={`aba${ativa ? ' aba--ativa' : ''}`} aria-current={ativa ? 'page' : undefined}>
            <svg viewBox="0 0 24 24" width="24" height="24" aria-hidden="true">
              <path d={aba.icone} fill="currentColor" />
            </svg>
            {aba.nome}
          </a>
        )
      })}
    </nav>
  )
}

export default App
